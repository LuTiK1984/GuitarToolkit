using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.UI;

public interface IAudioPlayback
{
    int SampleRate { get; }
    void PlaySamples(float[] samples);
    void PlaySequence(SampleSequence sequence);
    bool IsPlugin => false;
    int ProcessingErrors => 0;
    bool OutputAvailable => true;
    int OutputGeneration => 0;
    long? DeviceFrame => null;
    void PlayStream(IPlaybackStream stream);
    void StopPlayback();
}
