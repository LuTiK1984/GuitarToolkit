using AudioPlugSharp;
using GuitarToolkit.Plugin;
using GuitarToolkit.Core.Models;
using GuitarToolkit.Core.DSP;
using System.Diagnostics;
using System.Globalization;

CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;
Environment.SetEnvironmentVariable("GUITARTOOLKIT_PROFILE_DIR", System.IO.Path.Combine(AppContext.BaseDirectory, "probe-profile"));
if (args.Contains("--jam")) return JamProbe.Run();
if (args.Contains("--tabs")) return TabResizeProbe.Run();
var host = new ProbeHost();
var plugin = new GuitarToolkitPlugin { Host = host };
plugin.Initialize();
foreach (var port in plugin.InputPorts.Concat(plugin.OutputPorts))
{
    port.ForceBackingBuffer = true;
    port.SetMaxSize(512, EAudioBitsPerSample.Bits64);
}
void Resize(uint size)
{
    host.CurrentAudioBufferSize = size;
    foreach (var port in plugin.InputPorts.Concat(plugin.OutputPorts))
        port.SetCurrentBufferSize(size);
}
var output = (DoubleAudioIOPort)plugin.OutputPorts[0];
var input = (DoubleAudioIOPort)plugin.InputPorts[0];
var tone = new float[44100];
for (int i = 0; i < tone.Length; i++) tone[i] = (float)Math.Sin(2 * Math.PI * 440 * i / tone.Length);
plugin.PlaySequence(new SampleSequence(tone) { Loop = true });
int[] rates = [44100, 48000, 96000, 44100];
bool valid = true;

foreach (int rate in rates)
{
    host.SampleRate = rate;
    int crossings = 0;
    double prev = 0;
    for (int p = 0; p < rate; p += 256)
    {
        Resize((uint)Math.Min(256, rate - p));
        input.GetAudioBuffer(0).Clear();
        plugin.Process();
        foreach (var v in output.GetAudioBuffer(0))
        {
            if (v > 0 && prev <= 0) crossings++;
            prev = v;
        }
    }
    Console.WriteLine($"tone {rate} Hz, {crossings} positive crossings/s");
    valid &= Math.Abs(crossings - 440) <= 1;
}
plugin.StopPlayback();
plugin.Metronome.Start();
foreach (int rate in rates)
{
    host.SampleRate = rate;
    int first = -1, last = -1, count = 0;
    for (int p = 0; p < rate * 4; p += 256)
    {
        Resize((uint)Math.Min(256, rate * 4 - p));
        input.GetAudioBuffer(0).Clear();
        plugin.Process();
        int t = p;
        foreach (var v in output.GetAudioBuffer(0))
        {
            if (Math.Abs(v) > .001 && (last < 0 || t - last > rate / 6))
            {
                if (first < 0) first = t;
                last = t;
                count++;
            }
            t++;
        }
    }
    double bpm = (count - 1) * 60d * rate / (last - first);
    Console.WriteLine($"click {rate} Hz, {bpm:F2} BPM");
    valid &= Math.Abs(bpm - 120) < .1;
}
plugin.PlaySequence(new SampleSequence(tone) { Loop = true });
// Optional, deliberately synthetic managed pressure on a separate thread.
using var done = new CancellationTokenSource();
var pressure = args.Contains("--pressure") ? Task.Run(() =>
{
    while (!done.IsCancellationRequested)
    {
        for (int i = 0; i < 32; i++) GC.KeepAlive(new byte[32768]);
        Thread.Sleep(2);
    }
}) : Task.CompletedTask;
const int N = 20000;
var elapsed = new long[N];
Console.WriteLine("rate,frames,p50_us,p99_us,max_us,bytes,gc0,gc1,gc2,pause_ms,over_budget,blocks");
foreach (int rate in rates.Take(3))
foreach (uint size in new uint[] {32,64,128,256,512})
{
    host.SampleRate = rate;
    Resize(size);
    input.GetAudioBuffer(0).Fill(.125);
    for (int i = 0; i < 4000; i++) plugin.Process();
    var pause = GC.GetTotalPauseDuration();
    int g0 = GC.CollectionCount(0), g1 = GC.CollectionCount(1), g2 = GC.CollectionCount(2);
    long start = GC.GetAllocatedBytesForCurrentThread();
    for (int i = 0; i < N; i++)
    {
        long t = Stopwatch.GetTimestamp();
        plugin.Process();
        elapsed[i] = Stopwatch.GetTimestamp() - t;
    }
    long bytes = GC.GetAllocatedBytesForCurrentThread() - start;
    var paused = GC.GetTotalPauseDuration() - pause;
    int c0 = GC.CollectionCount(0)-g0, c1 = GC.CollectionCount(1)-g1, c2 = GC.CollectionCount(2)-g2;
    Array.Sort(elapsed);
    double us = 1e6 / Stopwatch.Frequency;
    int missed = elapsed.Count(t => t * us > size * 1e6 / rate);
    Console.WriteLine($"{rate},{size},{elapsed[N/2]*us:F2},{elapsed[N*99/100]*us:F2},{elapsed[^1]*us:F2},{bytes},{c0},{c1},{c2},{paused.TotalMilliseconds:F3},{missed},{N}");
    valid &= bytes == 0;
}
done.Cancel();
pressure.Wait();

plugin.Metronome.Stop();
plugin.StopPlayback();

foreach (int rate in rates.Take(3))
{
    host.SampleRate = rate;
    Resize(256);
    int n = 0;
    float hz = 0;
    for (int i = 0; i < 48; i++)
    {
        var signal = input.GetAudioBuffer(0);
        for (int j = 0; j < signal.Length; j++) signal[j] = .25 * Math.Sin(2 * Math.PI * 220 * n++ / rate);
        plugin.Process();
        valid &= signal.SequenceEqual(output.GetAudioBuffer(0)) && signal.SequenceEqual(output.GetAudioBuffer(1));
        if (plugin.Tuner.TryRead(rate, out float value, out _)) hz = value;
    }
    valid &= Math.Abs(hz - 220) < 1;
    Console.WriteLine($"input {rate} Hz, tuner {hz:F2} Hz");
    input.GetAudioBuffer(0).Clear();
    var chord = ChordPlayer.Synthesize(ChordLibrary.Get("C", "Major")!, rate);
    var scale = new[] { 0, 2, 4, 5, 7, 9, 11, 12 }.SelectMany(step =>
        NoteSynth.GenerateNote(220 * MathF.Pow(2, step / 12f), rate, .35f)).ToArray();
    foreach (var clip in new[] { chord, scale })
    {
        plugin.PlaySamples(clip);
        for (int p = 0; p < clip.Length; p += 256)
        {
            plugin.Process();
            var block = output.GetAudioBuffer(0);
            valid &= block.SequenceEqual(output.GetAudioBuffer(1));
            for (int j = 0; j < block.Length; j++)
                valid &= block[j] == (p + j < clip.Length ? clip[p + j] : 0);
        }
    }
}
Console.WriteLine(valid ? "PASS" : "FAIL");
return valid ? 0 : 1;

sealed class ProbeHost : IAudioHost
{
    public double SampleRate { get; set; } = 44100;
    public uint MaxAudioBufferSize => 512;
    public uint CurrentAudioBufferSize { get; set; }
    public EAudioBitsPerSample BitsPerSample => EAudioBitsPerSample.Bits64;
    public double BPM => 120;
    public long CurrentProjectSample => 0;
    public bool IsPlaying => true;
    public void SendNoteOn(int a, int b, float c, int d) {}
    public void SendNoteOff(int a, int b, float c, int d) {}
    public void SendCC(int a, int b, int c, int d) {}
    public void SendPolyPressure(int a, int b, float c, int d) {}
    public void ProcessAllEvents() {}
    public int ProcessEvents() => 0;
    public void BeginEdit(int a) {}
    public void PerformEdit(int a, double b) {}
    public void EndEdit(int a) {}
}
