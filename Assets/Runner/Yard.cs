using System.Collections.Generic;
using UnityEngine;

// One combined mesh per repeating section, no objects allocated while running.
internal sealed partial class Yard
{
    readonly Material mat = new Material(Resources.Load<Shader>("Yard"));
    readonly List<Vector3> points = new();
    readonly List<Color> colors = new();
    readonly List<int> indices = new();
    readonly Transform[] blocks = new Transform[9];
    readonly Transform[] hands = new Transform[2];
    readonly Dictionary<int,Color> palette = new();
    const int Steel=0x344657, White=0xf0f4ec, Gold=0xffb221, Dark=0x162636, Teal=0x13898c;
    const int Length=24;
    const int SceneryLayer=30;
    ReflectionProbe reflection;
    int probeJob=-1;
    internal int Quality {get;set;}=2;
    bool probeStarted;
    internal bool HasEnvironment=>mat.GetFloat("_EnvironmentReady")>.5f;

    // Capture only the fixed architecture once, before the first train comes into view.
    // The camera and the scene run in a moving origin, so the lookup is directional.
    void PrepareReflection(Transform root)
    {
        QualitySettings.realtimeReflectionProbes=true;
        foreach(var renderer in root.GetComponentsInChildren<MeshRenderer>(true))
            if(renderer.transform.parent==root || renderer.gameObject.name=="Canopy")
                renderer.gameObject.layer=SceneryLayer;
        var go=new GameObject("Viaduct reflection");
        go.transform.SetParent(root,false);
        go.transform.localPosition=new Vector3(0,2.6f,61);
        reflection=go.AddComponent<ReflectionProbe>();
        reflection.mode=UnityEngine.Rendering.ReflectionProbeMode.Realtime;
        reflection.refreshMode=UnityEngine.Rendering.ReflectionProbeRefreshMode.ViaScripting;
        reflection.timeSlicingMode=UnityEngine.Rendering.ReflectionProbeTimeSlicingMode.NoTimeSlicing;
        reflection.clearFlags=UnityEngine.Rendering.ReflectionProbeClearFlags.SolidColor;
        reflection.backgroundColor=new Color(.46f,.62f,.79f);
        reflection.cullingMask=1<<SceneryLayer;
        reflection.resolution=512;
        reflection.hdr=true;
        reflection.nearClipPlane=.2f;
        reflection.farClipPlane=1060;
        reflection.shadowDistance=0;
    }

    void UpdateReflection()
    {
        if(!reflection)return;
        if(!probeStarted){
            probeStarted=true;
            probeJob=reflection.RenderProbe();
        }else if(probeJob>=0 && reflection.IsFinishedRendering(probeJob) && reflection.realtimeTexture){
            mat.SetTexture("_CityMap",reflection.realtimeTexture);
            mat.SetFloat("_EnvironmentReady",1);
            Debug.Log("City reflection ready: "+reflection.realtimeTexture.width);
            reflection=null;
        }
    }

    void Box(float x,float y,float z,float w,float h,float l,int rgb,float roll=0,int kind=0)
    {
        Color c=Tint(rgb,kind); var center=new Vector3(x,y,z);
        var r=Quaternion.Euler(0,0,roll);
        var a=r*Vector3.right*w*.5f;
        var b=r*Vector3.up*h*.5f;
        var f=Vector3.forward*l*.5f;
        void Face(Vector3 p,Vector3 u,Vector3 v)
        {
            int k=points.Count;
            points.Add(p-u-v); points.Add(p+u-v); points.Add(p+u+v); points.Add(p-u+v);
            for(int j=0;j<4;j++) colors.Add(c);
            indices.Add(k); indices.Add(k+1); indices.Add(k+2);
            indices.Add(k); indices.Add(k+2); indices.Add(k+3);
        }
        Face(center+f,a,b); Face(center-f,b,a);
        Face(center+a,b,f); Face(center-a,f,b);
        Face(center+b,f,a); Face(center-b,a,f);
    }

    Mesh Bake(string label)
    {
        var mesh=new Mesh {name=label};
        if(points.Count>65535)mesh.indexFormat=UnityEngine.Rendering.IndexFormat.UInt32;
        mesh.SetVertices(points); mesh.SetColors(colors); mesh.SetTriangles(indices,0);
        mesh.RecalculateNormals();
        // The cab geometry is inspected by the seam test. Other baked meshes
        // never need a second, CPU-readable copy once uploaded.
        if(label!="Metro")mesh.UploadMeshData(true);
        points.Clear();colors.Clear();indices.Clear();
        return mesh;
    }

    Transform Finish(string label,Transform parent)
    {
        var go=new GameObject(label);
        go.transform.SetParent(parent,false);
        go.AddComponent<MeshFilter>().sharedMesh=Bake(label);
        go.AddComponent<MeshRenderer>().sharedMaterial=mat;
        return go.transform;
    }

    public Yard(Transform root,Transform camera)
    {
        for(int i=0;i<blocks.Length;i++)
        {
            Section(i);
            blocks[i]=Finish("Rail section "+i,root);
        }
        MakeDetail(root);
        MakeCity(root);
        Box(0,700,0,1800,1,1900,White,0,9);
        Box(0,0,870,1800,1500,1,White,0,9);
        Box(0,0,-870,1800,1500,1,White,0,9);
        for(int s=-1;s<=1;s+=2)Box(850*s,0,0,1,1500,1800,White,0,9);
        Finish("Clouds",root).GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        PrepareReflection(root);
        for(int i=0;i<2;i++)
        {
            int s=i*2-1;
            Glove(s);
            hands[i]=Finish("Glove "+i,camera);
            hands[i].gameObject.layer=29;
            hands[i].GetComponent<MeshRenderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
        }
    }

    internal void FinishLoading(){
        // Keep scratch capacity for a full district of leaves, not the skyline.
        int max=0;
        foreach(var group in clusters)max=Mathf.Max(max,group.Length);
        points.Capacity=colors.Capacity=max*4;
        indices.Capacity=max*6;
        sprigs.TrimExcess();
    }

    void Section(int id)
    {
        Track(id);
        Viaduct(id);
        Overhead(id);
    }
    public void Pose(float z,Stride motion)
    {
        MoveCity(z);
        z%=Length*blocks.Length;
        MoveDetail(z);
        int offset=Mathf.FloorToInt(z/Length);
        for(int i=-1;i<blocks.Length-1;i++)
        {
            int n=offset+i;
            blocks[(n+blocks.Length)%blocks.Length].localPosition=Vector3.forward*(n*Length-z);
        }
        UpdateTrainLight();
        UpdateReflection();
        motion.Arms(hands);
    }
}



