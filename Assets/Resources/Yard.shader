Shader "SubwayRun/Yard" {
 Properties {
  [NoScaleOffset] _CityMap ("City surroundings", Cube) = "" {}
  [HideInInspector] _EnvironmentReady ("Capture ready", Float) = 0
 }
 SubShader {
  Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
  Pass {
   Tags { "LightMode"="UniversalForwardOnly" }
   HLSLPROGRAM
   #pragma vertex vert
   #pragma fragment frag
   #pragma target 3.5
   #pragma multi_compile _ _MAIN_LIGHT_SHADOWS _MAIN_LIGHT_SHADOWS_CASCADE
   #pragma multi_compile_fragment _ _SHADOWS_SOFT _SHADOWS_SOFT_LOW _SHADOWS_SOFT_MEDIUM _SHADOWS_SOFT_HIGH
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
   #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
   TEXTURECUBE(_CityMap);
   SAMPLER(sampler_CityMap);
   CBUFFER_START(UnityPerMaterial)
    float _EnvironmentReady;
    float4 _TrainBounds[4];
   CBUFFER_END
   struct Out { float4 pos:SV_POSITION; float4 color:COLOR; float3 world:TEXCOORD0; float3 n:TEXCOORD1; float3 local:TEXCOORD2; };
   Out vert(float3 p:POSITION,float3 n:NORMAL,float4 tint:COLOR) {
    Out o;
    o.world=TransformObjectToWorld(p);
    o.pos=TransformWorldToHClip(o.world);
    o.n=TransformObjectToWorldNormal(n);
    o.color=tint;
    o.local=p;
    return o;
   }
   float hash(float2 p){
    float3 q=frac(p.xyx*float3(.1031,.11369,.13787));
    q+=dot(q,q.yzx+19.19);
    return frac((q.x+q.y)*q.z);
   }
   float noise(float2 p){
    float2 a=floor(p),b=frac(p);
    b=b*b*(3-2*b);
    return lerp(lerp(hash(a),hash(a+float2(1,0)),b.x),lerp(hash(a+float2(0,1)),hash(a+1),b.x),b.y);
   }
   float gravel(float2 uv){
    float2 id=floor(uv),v=frac(uv);
    float a=9,b=9,shade=.5;
    [unroll]for(int x=-1;x<=1;x++) [unroll]for(int y=-1;y<=1;y++){
     float2 j=float2(x,y);
     float2 delta=j+.08+.84*float2(hash(id+j),hash(id+j+41))-v;
     float d=dot(delta,delta);
     if(d<a){b=a;a=d;shade=(.4+hash(id+j+12)*1.4)*(.93+dot(delta,float2(.85,-.62)));}
     else b=min(d,b);
    }
    return shade*(.25+.8*smoothstep(0,.19,b-a));
   }
   float3 atmosphere(float3 dir,float3 L) {
     float h=max(0,dir.y);
     float sun=saturate(dot(dir,L));
     float3 sky=lerp(float3(1.27,1.34,1.47),float3(.098,.425,1.36),1-exp(-h*5.1));
     float2 p=dir.xz/max(.027,h+.052)*1.65;
     float f=0, w=.55;
     [unroll]for(int j=0;j<6;j++){
        f+=w*noise(p); w*=.54;
        p=mul(float2x2(1.7,1.07,-1.07,1.7),p);
     }
     float cloud=smoothstep(.62,.79,f)*smoothstep(.064,.19,h)*.92;
     sky=lerp(sky,lerp(float3(1.68,1.53,1.34),float3(.67,.77,.91),saturate((f-.59)*3.2)),cloud);
     return sky+float3(1,.77,.48)*(.18*pow(sun,5)+.82*pow(sun,32)+3.7*pow(sun,240));
   }

   // Low-altitude haze collects at the street level and thins towards the skyline.
   float3 aerial(float3 lit,float d,float3 V,float3 L,float density){
      float air=max(0,d-8)*density*exp(-max(0,-V.y*d)*.008);
      float3 horizon=float3(.60,.773,1.006)+float3(.71,.42,.17)*pow(saturate(dot(-V,L)),5);
      return lerp(lit,horizon,1-exp(-air*float3(1.09,1,.91)));
   }

   // Crevice shadow below the train and two short, widening pools of headlight.
   // The rolling track tiles use local coordinates, the vehicles use world space.
   float3 trackLight(float3 world,float3 lit,float3 baseColor,float3 N,float3 V){
      float coverage=0,spill=0,shine=0;
      [unroll]for(int k=0;k<4;k++){
         float4 b=_TrainBounds[k];
         float x=abs(world.x-b.x),z=b.y-world.z;
         float2 gap=max(float2(x-1.04,max(z+.24,world.z-b.z+.18)),0);
         coverage=max(coverage,1-smoothstep(.02,.88,length(gap)));
         if(b.w>.5 && z>0 && z<11){
            float width=.27+.18*z;
            float offset=(x-.9)/width;
            float beam=exp(-offset*offset)*smoothstep(.08,1.23,z)*(1-smoothstep(2,11,z));
            float3 ray=normalize(float3(sign(b.x-world.x)*(x-.9),1.18,z));
            spill+=beam*saturate(dot(N,ray));
            shine+=beam*pow(saturate(dot(N,normalize(ray+V))),42);
         }
      }
      return lit*(1-.81*coverage)+float3(1,.714,.403)*(baseColor*spill*1.91+.14*shine);
   }

   // Shade each facade in metre units. Filter thin frames as they become sub-pixel.
   float3 district(float3 surface,float3 pos,float3 N,float3 V,float3 L,float type,float d,float visibility){
     float daylight=saturate(dot(N,L))*visibility;
     float3 irradiance=float3(.234,.325,.479)+float3(2.14,1.518,.906)*daylight;
     float2 face=float2(dot(pos.xz,float2(-N.z,N.x)),pos.y);
     float3 lit=surface*irradiance;
     if(type!=17 && abs(N.y)<.2){
        bool office=type==15;
        float2 uv=face/(office?float2(1.63,3.6):float2(2.66,3));
        float2 id=floor(uv),f=abs(frac(uv)-.5);
        float pane=hash(id);
        float2 aa=clamp(fwidth(uv)*.53,.009,.42);
        float2 inset=office?float2(.463,.443):float2(.337,.309);
        float2 mask=1-smoothstep(inset-aa,inset+aa,f);
        float3 R=reflect(-V,N);
        float2 coord=R.xz*(3.2+R.y*.15)+.01*(pane-.5);
        float skyline=.095+hash(floor(coord*8))*.22;
        float horizon=smoothstep(skyline-.017,skyline+.012,R.y);
        float gleam=pow(saturate(dot(R,L)),64);
        float3 sky=lerp(float3(.53,.76,.99),float3(.10,.32,.61),saturate(1.45*R.y));
        float3 reflected=lerp(float3(.049,.086,.138)+.12*hash(floor(coord*17)),sky,horizon);
        float3 glass=0;
        if(office){
            if(_EnvironmentReady>.5){
                float3 dir=normalize(R+float3(.011*(pane-.5),.035+.009*(pane-.5),.002));
                float3 city=SAMPLE_TEXTURECUBE_LOD(_CityMap,sampler_CityMap,dir,1.55+.64*pane).rgb;
                reflected=lerp(reflected,city,.48);
            }
            float louvers=step(.78,hash(id+74))*step(frac(uv.y),.22+.64*pane);
            glass=surface*(float3(.059,.071,.082)+reflected*.92)*(.76+.39*pane)+gleam*float3(.86,.64,.4);
            glass+=float3(.23,.17,.096)*daylight*step(.87,pane);
            glass=lerp(glass,float3(.315,.297,.256)*irradiance,louvers*.31);
            lit=surface*irradiance*.29;
            lit+=.21*daylight*step(.479,f.y);
        }else{
            glass=reflected*(.09+.21*pane)+.015;
            glass+=step(pane,.18)*float3(.31,.246,.17)*daylight;
            float shadow=smoothstep(.25,.36,f.y);
            float shade=hash(floor(float2(uv.x*.5,uv.y*.25)));
            float shutter=step(.73,pane)*smoothstep(.56,.62,frac(uv.y));
            glass=lerp(glass,lit*.59,shutter);
            glass*=.52+.48*smoothstep(.016,.046,abs(f.y-.125));
            lit*=.83+.17*shade;
            lit*=1-.33*step(.431,f.x)-.19*step(.47,f.y);
            lit*=.96-.16*shadow+.1*noise(face*float2(1,.1));
            glass*=.49+.51*smoothstep(.008,.057,f.x);
            mask.x*=.61+.39*smoothstep(.008,.034,f.x);
            mask.y*=.79+.21*smoothstep(.006,.025,abs(f.y-.127));
        }
        lit=lerp(lit,glass,mask.x*mask.y);
     }
     lit*=.41+.59*smoothstep(-13,29,pos.y);
     float3 result=aerial(lit,d,V,L,.00094);
     if(type==17){
        float canopy=noise(pos.xz*.86)*.44+noise(pos.xz*.21)*.32+noise(pos.xz*.069)*.24;
        float3 forest=surface*(.27+1.22*canopy)*irradiance;
        result=lerp(forest,float3(.42,.61,.864),.215+.27*smoothstep(470,710,d));
     }
     return result;
   }

   // Attenuate fine patterns when one pixel spans multiple grooves.
   float micro(float2 st){
      float width=max(length(ddx(st)),length(ddy(st)));
      return (noise(st)-.5)*(1-smoothstep(.35,1.5,width));
   }
   float3 fallbackReflection(float3 R,float3 p,float blur){
     float angle=atan2(R.x,abs(R.z)+.0001);
     float u=angle*5.2+.016*p.z;
     float building=hash(float2(floor(u),1));
     float height=.076+.36*building;
     float horizon=smoothstep(height-blur,height+blur,R.y);
     float3 sky=lerp(float3(.85,.89,.93),float3(.18,.41,.78),saturate(R.y*1.52));
     float3 block=lerp(float3(.046,.074,.094),float3(.47,.451,.395),building);
     float2 grid=frac(float2(u*13,R.y*54));
     float panes=hash(floor(float2(u*13,R.y*54)));
     block*=.69+.48*panes;
     block*=1-.43*step(.22,grid.x)*step(.24,grid.y)*saturate(1-blur*6);
     float3 city=lerp(block,sky,horizon);
     float treeline=-.062+.09*noise(R.xz*38);
     float3 foliage=float3(.045,.071,.022)*(.6+noise(R.xy*91));
     city=lerp(foliage,city,smoothstep(treeline-blur,treeline+blur,R.y));
     return lerp(float3(.084,.072,.059),city,smoothstep(-.29-blur,-.12+blur,R.y));
   }
   // Realtime probe mip levels approximate rough surfaces. The analytic fallback
   // covers initial frames and devices without reflection capture.
   float3 railReflection(float3 R,float3 p,float blur){
     float3 sampleDir=normalize(R+float3(.006*p.x,.012*(p.y-1.65),.003*p.z));
     float3 radiance=0;
     if(_EnvironmentReady>.5)
        radiance=SAMPLE_TEXTURECUBE_LOD(_CityMap,sampler_CityMap,sampleDir,clamp(blur*31,.35,6)).rgb;
     else radiance=fallbackReflection(R,p,blur);
     return radiance;
   }
   float3 metro(float3 p,float3 V,float3 N,float3 L,float3 color,float type,float shadow,float d){
     float2 uv=float2(p.x+p.z,p.y);
     float streak=micro(uv*float2(39,1.3));
     float fine=micro(uv*float2(4,462));
     float broad=noise(uv*float2(3.9,2.7))-.5;
     float dust=saturate(.42+.62*streak+.75*broad+.19*micro(uv*81));
     // Slight panel waviness and brushed metal grain. Anchor all wear to the vehicle.
     float ripple=.0035*sin(17*p.z+1.8*p.y)+.007*broad;
     float deformation=type==22?.27:1;
     N=normalize(N+float3(ripple,.004*streak+.008*fine+ripple,ripple*.7)*deformation);
     float3 R=reflect(-V,N);
     float facing=saturate(dot(V,N));
     float rim=pow(1-facing,4);
     float sun=saturate(dot(N,L))*shadow;
     float3 light=float3(.335,.418,.546)+sun*float3(1.98,1.399,.821);
     float3 tint=float3(1,.84,.64);
     float glint=saturate(dot(R,L));
     float dirt=(1-smoothstep(.54,1.24,p.y+.12*streak))*(.23+.54*dust);
     float3 env=railReflection(R,p,.063+.042*dust+.039*dirt);
     float3 body=color*(light*.38+env*(.8+.37*rim));
     body*=.986+.052*streak+.24*fine+.052*broad;
     body*=lerp(1,float3(.61,.488,.41),dirt);
     body+=float3(.039,.065,.109)*smoothstep(2.58,2.88,p.y);
     // Long highlight along the rolled shoulder, narrow across the grain.
     float3 H=normalize(L+V);
     float3 T=normalize(cross(float3(0,1,.0001),N)+float3(.0001,0,0));
     float lobe=exp(-26*pow(abs(dot(H,T)),2)-130*pow(abs(dot(H,cross(N,T))),2));
     body+=tint*shadow*(.27*pow(glint,12)+lobe*1.32*sun)*(1-.68*dirt);
     float3 blue=float3(.001,.079,.325)*light+env*float3(.024,.108,.212)*(1+rim);
     blue+=tint*shadow*.69*pow(glint,83);
     float blur=.012+.017*dust+.031*smoothstep(7,38,d);
     float3 crisp=railReflection(R,p,blur);
     float3 glass=float3(.005,.012,.018)+crisp*(.229+.58*rim);
     if(type==22){
        float2 inside=p.zy-.54*V.zy/max(.38,abs(V.x));
        float pole=1-smoothstep(.008,.027,abs(frac(inside.x*.64)-.5));
        float strip=1-smoothstep(.012,.046,abs(inside.y-2.39));
        float3 through=railReflection(normalize(R+float3(0,.115,.043)),p,.022);
        glass=float3(.005,.013,.014)+lerp(crisp,through,.33)*float3(.239,.273,.244)*(1+1.46*rim);
        glass+=float3(.135,.104,.063)*(pole*.69+strip*.58);
        glass*=.64+.36*smoothstep(1.49,1.78,p.y);
     }
     glass+=float3(.042,.047,.039)*step(.725,frac(p.z*.714))*smoothstep(2.2,2.48,p.y);
     glass+=tint*shadow*pow(glint,185);
     if(type==22)body=glass;
     if(type==21)body=blue;
     if((type==19 || type==24) && p.z<1.56){
        float x=abs(p.x),y=p.y;
        float2 shape=float2(x/(.993+.176*(y-2.03)),(y-2.05)/.897);
        float r=pow(dot(pow(abs(shape),3.22),float2(1,1)),1/3.22);
        // The sloping blue cowl wraps around the smoked windscreen.
        if(r<1.119)body=blue*(.8+.37*smoothstep(1,1.114,r));
        if(r<.985)body=float3(.008,.013,.021)+crisp*(.091+.16*rim);
        float2 aperture=float2(x/(.843+.15*(y-2)),(y-1.951)/.575);
        float opening=pow(dot(pow(abs(aperture),5),float2(1,1)),.2);
        if(opening<1.03)body=float3(.154,.163,.171)*light;
        if(opening<1.012)body=float3(.012,.023,.033);
        if(opening<.978){
            // Parallax through tinted glass to the dashboard and cab dividers.
            float2 cab=p.xy-.73*V.xy/max(.54,-V.z);
            float post=1-smoothstep(.024,.061,abs(abs(cab.x)-.67));
            float dashboard=1-smoothstep(1.54,1.566,cab.y-.065*abs(cab.x));
            float3 cabin=lerp(float3(.044,.055,.062),float3(.01,.017,.018),dashboard);
            cabin+=float3(.072,.057,.038)*post*(1-dashboard);
            cabin+=float3(.061,.058,.051)*(1-smoothstep(.01,.027,abs(cab.y-1.556-.065*abs(cab.x))));
            float edge=smoothstep(.82,.984,opening);
            body=glass*(.83+.28*smoothstep(1.65,2.23,y))+cabin*(.67-.41*rim);
            body+=float3(.106,.087,.063)*dust*edge;
            body*=1-.43*edge;
        }
        float2 lens=float2((x-.935)*.778+(y-1.233)*.628,(x-.935)*.628-(y-1.233)*.778);
        float pod=length(lens/float2(.352,.141+.075*lens.x));
        if(pod<1.061)body=float3(.22,.24,.26)*light;
        if(pod<1)body=float3(.009,.013,.019)+crisp*.118+float3(.092,.067,.034)*(1-pod);
        if(type==24 && pod<1.8){
            float a=length(float2(x-.85,y-1.13));
            float b=length(float2(x-.961,y-1.214));
            float f=length(float2(x-1.072,y-1.386));
            body+=float3(1,.63,.286)*(exp(-a*19)+.71*exp(-b*21)+.45*exp(-f*28));
        }
        if(y<.758)body*=.27;
        if(y<1.04)body*=.79+.19*smoothstep(.76,1.02,y);
        if(abs(y-.816)<.007)body*=.26;
     }
     body*=.72+.28*smoothstep(.62,1.08,p.y+.08*dust);
     return aerial(body,d,V,L,.00158);
   }

   half4 frag(Out i):SV_Target {
    float3 V=normalize(_WorldSpaceCameraPos-i.world),N=normalize(i.n);
    float d=distance(i.world,_WorldSpaceCameraPos);
    float2 p=abs(N.y)>.55?i.local.xz:float2(abs(N.x)>.55?i.local.z:i.local.x,i.local.y);
    float kind=round(i.color.a*10);
    float3 L=GetMainLight().direction;
    if(kind==9) return half4(atmosphere(-V,L),1);
    Light sun=GetMainLight(TransformWorldToShadowCoord(i.world));
    float shadow=lerp(sun.shadowAttenuation,.85,smoothstep(65,83,d));
    if(kind>=15 && kind<=17) return half4(district(i.color.rgb,i.local,N,V,L,kind,d,shadow),1);
    float3 c=i.color.rgb;
    if((kind>=19 && kind<=22)||kind==24)return half4(metro(i.local,V,N,L,c,kind,shadow,d),1);
    float2 q=i.local.xz;
    float coarse=noise(p*.77);
    float fleck=.5+micro(p*67);
    float grain=fleck*.38+noise(p*7)*.39+coarse*.23;
    float3 spec=0;
    float rough=.8,metal=0;
    float railDist=abs(abs(frac(q.x/3.2+.5)-.5)*3.2-.7525);
    float tieDist=abs(frac(q.y/.6)-.5)*.6;
    float fresnel=pow(1-saturate(dot(V,N)),5);
    float ao=1;
    if(kind==23){
      // Water collects at the edges and foot traffic polishes the centre strip.
      float edge=abs(q.x);
      float runoff=micro(q*float2(96,1.2))+.67*micro(q*float2(18,.5));
      float traffic=1-smoothstep(.15,.56,edge+.072*runoff);
      float scale=saturate(.41+coarse*.3+.38*runoff-.46*traffic);
      float2 tread=q*float2(25,43);
      float2 grooves=abs(frac(tread)-.5);
      float stipple=smoothstep(.19,.34,length(grooves));
      float fade=1-smoothstep(2,8,d);
      c*=.62+.47*grain+.16*runoff+.12*traffic;
      c*=lerp(1,float3(.79,.73,.67),scale);
      c*=1-.12*(1-stipple)*fade;
      c*=1-.16*step(.53,edge);
      N=normalize(N+float3(.027*runoff,0,.043*micro(q*float2(16,130))));
      rough=.39+.26*scale;metal=.46;
      ao=.66+.34*smoothstep(.0,.21,abs(edge-.71));
      spec=railReflection(reflect(-V,N),i.local,.134)*(.19+.39*fresnel)*(.83-.36*scale);
    }else if(kind==18){
      float rib=frac(p.y*10.87);
      float drip=micro(p*float2(16,.55))+.47*micro(p*float2(57,1));
      float seam=abs(frac(p.x/3+.5)-.5);
      float lower=1-smoothstep(.4,1.6,p.y+drip*.57);
      float deposits=.42*lower+.61*(1-smoothstep(.012,.078,seam+.023*drip));
      float holes=micro(p*float2(179,163));
      c*=(.79+.21*grain+.16*holes+.08*drip)*lerp(1,float3(.66,.58,.51),deposits);
      c*=lerp(.98,.6+.39*smoothstep(.12,.32,rib)+.28*step(.86,rib),1-smoothstep(12,37,d));
      rough=.51+.21*deposits;metal=.23;
      spec=railReflection(reflect(-V,N),i.local,.16)*(.042+.094*fresnel);
    }else if(kind==1||kind==11){
      if(kind==1)c*=lerp(gravel(q*18),.62,smoothstep(8,21,d));
      else c*=.48+.54*smoothstep(-.05,0,i.local.y);
      float oil=(1-smoothstep(.08,.53,abs(frac(q.x/3.2+.5)-.5)*3.2))*(.51+.48*coarse);
      c*=(.41+.93*grain)*(1-.52*oil);
      c*=lerp(float3(.69,.47,.36),1,smoothstep(.04,.46,railDist));
      ao=(.48+.52*smoothstep(.11,.21,tieDist))*(.46+.54*smoothstep(.045,.23,railDist));
    }else if(kind==2){
      float stain=noise(float2(q.x*6,q.y*28));
      float chip=micro(q*float2(91,118));
      float oil=(1-smoothstep(.04,.48,abs(frac(q.x/3.2+.5)-.5)*3.2))*(.51+.48*coarse);
      c*=(.36+.83*grain+.32*stain+.46*chip)*(1-.41*oil);
      c*=.83+.31*hash(float2(floor(q.y/.6),floor(q.x/3.2+.5)));
      N=normalize(N+float3(.13*chip,0,.12*(fleck-.5)));
      ao=.48+.52*smoothstep(.11,.32,railDist);
      c*=lerp(float3(.74,.48,.31),1,smoothstep(.12,.32,railDist+stain*.1));
      c*=.73+.27*smoothstep(-.045,-.011,i.local.y);
    }else if(kind==3){
      float lathe=micro(q*float2(552,.93));
      float edge=smoothstep(.012,.027,railDist+lathe*.004);
      float wear=.5+lathe;
      N=normalize(N+float3(lathe*.031,0,.007*(coarse-.5)));
      c=lerp(float3(.54,.53,.51),float3(.211,.118,.063),edge)*(.79+.31*wear);
      rough=.19+.08*wear+.22*edge;metal=.91;
      float3 reflected=railReflection(reflect(-V,N),i.local,.04+.04*edge);
      spec=reflected*(.63+.24*wear)*(.64+.36*shadow)*(1-.6*edge);
    }else if(kind==4){
      float2 uv=p*float2(1.02,.32);
      float pane=hash(floor(uv));
      float2 f=frac(uv);
      float3 ref=reflect(-V,N);
      float tower=hash(floor(ref.xz*11));
      float outdoors=smoothstep(.03,.07,ref.y-tower*.28);
      float3 glass=lerp(float3(.052,.087,.107)*(.41+tower),float3(.34,.45,.53),outdoors);
      float blinds=step(pane,.35)*(.38+.25*sin(440*p.y));
      c=lerp(float3(.018,.025,.029),float3(.21,.187,.138),blinds);
      spec=(.13+.56*fresnel+.17*pane)*glass;
      ao=.53+.47*smoothstep(.01,.1,min(f.x,1-f.x));
      rough=.19;
    }else if(kind==5||kind==13){
      float runs=.5+micro(p*float2(19,.63))*.64+micro(p*float2(44,.2))*.36;
      float stain=smoothstep(.51,.71,runs)*noise(p*float2(1.7,2.3));
      float pore=micro(p*172);
      float spall=smoothstep(.68,.85,noise(p*13)+pore*.27);
      c*=.52+.84*grain+.26*pore-.38*stain-.21*spall;
      c*=lerp(1,float3(.88,.754,.63),stain);
      float2 bump=float2(.115*pore+.14*(fleck-.5),.095*micro(p.yx*93));
      N=normalize(N+(abs(N.y)>.55?float3(bump.x,0,bump.y):abs(N.x)>.55?float3(0,bump.y,bump.x):float3(bump,0)));
      rough=.88-.17*stain;
      if(kind==13){
        float2 brick=p*float2(4,12);
        brick.x+=fmod(floor(brick.y),2)*.5;
        c*=.55+.82*hash(floor(brick));
        if(frac(brick.x)<.04||frac(brick.y)<.095)c=lerp(c,float3(.31,.265,.222),.63);
      }else{
        float2 joint=abs(frac(p*float2(.5,.8)+.5)-.5);
        float dist=min(joint.x*2,joint.y*1.25);
        c*=.46+.54*smoothstep(.002,.012,dist);
        c*=.81+.19*smoothstep(.01,.075,dist+.032*(runs-.5));
        if(length(frac(p*float2(1,1.6))-.5)<.023)c*=.31;
      }
      ao=.44+.56*smoothstep(0,1.5,i.local.y);
      if(abs(i.local.x)<7.6)c*=.62+.38*smoothstep(.23,1.05,i.local.y+.28*stain);
    }else if(kind==6){
      float2 uv=float2(i.local.x*1.3+i.local.y,i.local.z)*800;
      float weave=sin(uv.x+uv.y)*sin(uv.x-uv.y);
      c*=.73+.34*noise(210*p)+.14*weave;
      rough=.58;
      spec=float3(.016,.019,.024)*pow(1-saturate(dot(N,V)),3);
    }else if(kind==8){
      c*=.49+.68*grain;spec=c*(.29+.52*saturate(dot(-V,L)));
    }else if(kind==10){
      float oxide=smoothstep(.22,.82,.49+.55*micro(p*24)+.49*micro(p*105)+.26*micro(p*3));
      c=lerp(float3(.044,.031,.024),float3(.169,.071,.035),oxide);
      c*=.57+.71*grain+.39*micro(p*113);
      ao=.47+.53*smoothstep(.016,.14,i.local.y);
      rough=.52+.32*oxide;metal=.51-.42*oxide;
    }else if(kind==12){
      if(frac((p.y+p.x)*2.85)<.52)c=float3(.021,.019,.016);
      float chips=smoothstep(.74,.89,noise(p*18)+.37*micro(p*93));
      c=lerp(c*(.51+grain),float3(.19,.149,.119),chips*.79);
      rough=.52+.26*chips;
    }else if(kind==25){
      // Embossed anti-slip tread, aligned with the slope and worn down in the middle.
      float2 stamp=float2(q.x+q.y,q.x-q.y)*15;
      float2 cell=frac(stamp)-.5;
      float pattern=step(.5,frac((floor(stamp.x)+floor(stamp.y))*.5));
      float2 tooth=lerp(cell,cell.yx,pattern);
      float height=(1-smoothstep(.68,1,length(tooth*float2(2.61,7.4))))*(1-smoothstep(3,11,d));
      float polished=1-smoothstep(.16,1.12,abs(q.x)+.09*micro(q*float2(16,1)));
      c*=.44+.44*grain+.37*height+.23*polished;
      N=normalize(N+float3(.16*height*tooth.x,0,.12*height*(pattern-.5)));
      rough=.74-.27*polished;metal=.44;
      spec=railReflection(reflect(-V,N),i.local,.16)*(.08+.17*fresnel);
    }else c*=.5+.81*grain;
    // Cook-Torrance direct reflection with GGX distribution and Schlick Fresnel.
    float3 H=normalize(L+V);
    float nl=saturate(dot(N,L)),nv=max(.02,saturate(dot(N,V))),nh=saturate(dot(N,H));
    float a2=rough*rough*rough*rough;
    float denom=nh*nh*(a2-1)+1;
    float D=a2/(3.14159*denom*denom+.0001);
    float k=(rough+1)*(rough+1)*.125;
    float G=.25/((nl*(1-k)+k)*(nv*(1-k)+k));
    float3 F0=lerp(.028,c,metal);
    float3 F=F0+(1-F0)*pow(1-saturate(dot(H,V)),5);
    float3 direct=(c*(1-metal)+D*F*G)*nl*float3(2.17,1.67,1.12)*shadow;
    float3 bounce=lerp(float3(.261,.224,.179),float3(.415,.556,.755),saturate(N.y*.5+.5));
    float3 indirect=c*(bounce+float3(.077,.054,.028)*saturate(-dot(N,L)));
    float3 lit=ao*(indirect+spec+direct);
    if(i.world.y<.21 && abs(i.world.x)<4.8 && i.world.z<96)
       lit=trackLight(i.world,lit,c,N,V);
    if(kind==7)lit=c*2.45;
    if(kind==26)lit=c*float3(10.7,8.94,7.21);
    if(kind==14){
      float gleam=pow(saturate(dot(reflect(-V,N),normalize(float3(.36,.26,-.91)))),14);
      lit=i.color.rgb*(.68+.52*abs(N.z)+.24*saturate(N.y))+gleam*float3(.67,.54,.26);
    }
    return half4(aerial(lit,d,V,L,.00158),1);
   }
   ENDHLSL
  }
  UsePass "Universal Render Pipeline/Lit/ShadowCaster"
 }
}

