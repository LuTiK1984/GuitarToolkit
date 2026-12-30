using GuitarToolkit.Core.DSP;

namespace GuitarToolkit.UI;

public interface IAudioPlayback
{
    int SampleRate { get; }
    void PlaySamples(float[] samples);
    void PlaySequence(SampleSequence sequence);
    long? DeviceFrame => null;
    void StopPlayback();
}
