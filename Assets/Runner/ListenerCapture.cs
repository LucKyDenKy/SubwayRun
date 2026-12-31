using UnityEngine;

// Test-only tap on the game's AudioListener. No microphone or system capture.
public sealed class ListenerCapture : MonoBehaviour
{
    float[] pcm;
    volatile int written;
    volatile bool recording;
    public void Begin(int seconds){
        pcm=new float[AudioSettings.outputSampleRate*2*seconds];
        written=0;
        recording=true;
    }
    void OnAudioFilterRead(float[] data,int channels){
        if(!recording || channels!=2)return;
        int count=System.Math.Min(data.Length,pcm.Length-written);
        System.Array.Copy(data,0,pcm,written,count);
        written+=count;
    }
    public int Save(string path){
        recording=false;
        int count=written;
        byte[] bytes=new byte[4*count];
        System.Buffer.BlockCopy(pcm,0,bytes,0,bytes.Length);
        System.IO.File.WriteAllBytes(path,bytes);
        return count;
    }
}
