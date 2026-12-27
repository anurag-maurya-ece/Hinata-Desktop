namespace Itachi.Voice;

/// <summary>Two short broadband transients separated by quiet. Sample clock, 16 kHz mono.</summary>
public sealed class DoubleClap
{
    long samples, first=-32000, inhibit;
    double noise=.006;
    int quiet, hot;
    bool sharp;

    public void Reset()
    {
        quiet=hot=0;
        first=-32000;
        sharp=false;
    }

    public bool Feed(ReadOnlySpan<float> audio)
    {
        if(audio.IsEmpty) return false;
        samples+=audio.Length;
        if(samples<inhibit) return false;
        double energy=0, change=0, peak=0, previous=audio[0];
        foreach(var sample in audio)
        {
            peak=Math.Max(peak,Math.Abs(sample));
            energy+=sample*sample;
            change+=(sample-previous)*(sample-previous);
            previous=sample;
        }
        var rms=Math.Sqrt(energy/audio.Length);
        if(rms>Math.Max(.023,noise*3.7) && peak>.095)
        {
            if(hot==0 && quiet<1280) { quiet=0; return false; }
            hot+=audio.Length;
            sharp|=change>energy*.38 && peak>rms*1.7;
            quiet=0;
            return false;
        }

        noise=.96*noise+.04*Math.Min(.035,rms);
        quiet+=audio.Length;
        if(hot==0 || quiet<960) return false;
        bool candidate=sharp && hot<=2048;
        hot=0; sharp=false;
        if(!candidate){first=-32000;return false;}
        long delta=samples-first;
        first=samples;
        if(delta is <3200 or >12800) return false;
        Reset();
        inhibit=samples+48000;
        return true;
    }
}
