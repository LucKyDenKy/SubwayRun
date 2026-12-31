using System.Collections;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.LowLevel;

public sealed class RunVerification : MonoBehaviour
{
    Keyboard keyboard;
    int failures;
    IEnumerator Press(Key key)
    {
        InputSystem.QueueStateEvent(keyboard,new KeyboardState(key));
        yield return null;
        InputSystem.QueueStateEvent(keyboard,new KeyboardState());
        yield return null;
    }
    void Check(bool valid,string name)
    {
        Debug.Log("Run verification "+name+" "+(valid?"PASS":"FAIL"));
        if(!valid) failures++;
    }
    IEnumerator Start()
    {
        Application.runInBackground=true;
        keyboard=InputSystem.AddDevice<Keyboard>();
        var r=GetComponent<TrainingRun>();
        yield return new WaitForSeconds(.6f);
        if(System.Array.IndexOf(System.Environment.GetCommandLineArgs(),"-inspectYard")>=0)
        {
            yield return Press(Key.H);
            yield return Press(Key.T);
            int frame=Time.frameCount;
            float started=Time.realtimeSinceStartup;
            foreach(int marker in new[]{11, 58, 67, 221})
            {
                while(r.Distance<marker) yield return null;
                Debug.Log("Scenery marker "+marker);
            }
            Debug.Log("Scenery average fps "+(Time.frameCount-frame)/(Time.realtimeSinceStartup-started));
            yield return Press(Key.T);
            yield return Press(Key.H);
        }
        Check(r.Distance>0,"forward");
        foreach(bool fast in new[]{false,true})
        {
            if(fast) yield return Press(Key.T);
            Check(r.Fast==fast,"speed");
            yield return Press(Key.A);
            yield return Press(Key.LeftArrow);
            yield return new WaitForSeconds(.3f);
            Check(r.Lane==-1 && Camera.main.transform.position.x< -3,"left boundary");
            yield return Press(Key.D);
            yield return Press(Key.RightArrow);
            yield return new WaitForSeconds(.6f);
            Check(r.Lane==1 && Camera.main.transform.position.x>3,"double change");
            yield return Press(Key.Space);
            yield return new WaitForSeconds(.22f);
            Check(r.Height>1,"jump");
            yield return Press(Key.Escape);
            float z=r.Distance,y=r.Height;
            yield return Press(Key.A);
            yield return new WaitForSeconds(.15f);
            Check(r.Paused && r.Distance==z && r.Height==y && r.Lane==1,"freeze");
            yield return Press(Key.Escape);
            yield return new WaitForSeconds(.7f);
            Check(!r.Paused && r.Height==0 && r.Distance>z,"resume and land");
            yield return Press(Key.A);
            yield return Press(Key.S);
            yield return new WaitForSeconds(.26f);
            Check(r.Slide==1 && r.Lane==0 && Camera.main.transform.position.y<.8f,"slide");
            yield return new WaitForSeconds(.7f);
            Check(r.Slide==0 && Camera.main.transform.position.y>1.5f,"stand");
            yield return Press(Key.B);
            Check(r.Bob==fast,"bob toggle");
        }
        InputSystem.RemoveDevice(keyboard);
        Application.Quit(failures==0?0:1);
    }
}
