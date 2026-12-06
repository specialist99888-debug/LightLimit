using UnityEngine;
namespace LightLimit
{
    public sealed class GameAudio : MonoBehaviour
    {
        AudioSource music, fx; AudioClip tap, click, milestone;
        public void Initialize()
        {
            music=gameObject.AddComponent<AudioSource>();fx=gameObject.AddComponent<AudioSource>();
            music.loop=true;music.spatialBlend=fx.spatialBlend=0;
            tap=Tone(.10f,420,680);click=Tone(.045f,650,440);milestone=Tone(.6f,220,660);
            int sampleRate=24000;var samples=new float[sampleRate*16];
            for(int i=0;i<samples.Length;i++){double t=(double)i/sampleRate; samples[i]=(float)((System.Math.Sin(t*System.Math.PI*2*55)+.45*System.Math.Sin(t*System.Math.PI*2*82.5)+.2*System.Math.Sin(t*System.Math.PI*2*110))*.065*(.65+.35*System.Math.Cos(t*System.Math.PI*2/16)));}
            music.clip=AudioClip.Create("Original cosmic ambient",samples.Length,1,sampleRate,false);music.clip.SetData(samples,0);music.Play();
        }
        static AudioClip Tone(float seconds,float from,float to)
        {
            int rate=24000;var data=new float[(int)(rate*seconds)];double phase=0;
            for(int i=0;i<data.Length;i++){float f=(float)i/data.Length;phase+=Mathf.Lerp(from,to,f)*Mathf.PI*2/rate;data[i]=(float)System.Math.Sin(phase)*Mathf.Sin(f*Mathf.PI)*Mathf.Exp(-f*3)*.22f;}
            var clip=AudioClip.Create("Original synth cue",data.Length,1,rate,false);clip.SetData(data,0);return clip;
        }
        public void Apply(PlayerSettings s) { music.volume=s.musicVolume;fx.volume=s.soundVolume; }
        public void Tap() { fx.pitch=1;fx.PlayOneShot(tap,.45f); }
        public void Click() { fx.pitch=1;fx.PlayOneShot(click,.4f); }
        public void Milestone() { fx.pitch=1;fx.PlayOneShot(milestone,.7f); }
    }
}
