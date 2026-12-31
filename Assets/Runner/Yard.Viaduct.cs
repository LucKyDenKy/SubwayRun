using UnityEngine;
using static UnityEngine.Mathf;

internal sealed partial class Yard
{
    void Viaduct(int id)
    {
        // Box girder, bearings and flared pier. Street level is 13 m below the rails.
        Box(0,-.49f,12,13.6f,.51f,24,0xc2bdb0,0,5);
        Box(0,-1.49f,12,10.6f,1.56f,24,0xb5ab9c,0,5);
        Box(0,-3,12,8.8f,1,3.25f,0xb9b2a7,0,5);
        Box(0,-8,12,3.15f,10,2.95f,0xbab7af,0,5);
        for(int s=-1;s<=1;s+=2){
            Box(s*2.91f,-2.4f,12,1.14f,.28f,1.16f,Steel);
            Box(s*2.21f,-4.4f,12,1.35f,4,2.82f,0xb6afa2,-s*33,5);
            Box(s*5.82f,.015f,12,1.82f,.51f,24,0xcac4b9,0,5);
            Box(s*6.64f,.28f,12,.26f,.73f,24,0xd7d4cb,0,5);
            Box(s*5.09f,.284f,12,.097f,.014f,24,0xffbc49);
            for(int j=0;j<12;j++){
                Box(s*5.8f,.276f,j*2,1.55f,.009f,.018f,0x686257);
                Box(s*4.84f,.11f,j*2+.25f,.07f,.27f,.055f,Steel);
            }
            for(int j=0;j<2;j++)
                Tube(new Vector3(s*4.82f,.06f+j*.094f,0),new Vector3(s*4.82f,.06f+j*.094f,24),.038f,.038f,j==1?0x725343:0x35312e);
            bool acoustic=s==1?id==0||id==1||id==5:id==3||id==6||id==7;
            if(acoustic){
                Box(s*6.65f,1.54f,12,.13f,1.84f,24,0x9eafb8,0,18);
                Box(s*6.65f,2.5f,12,.23f,.085f,24,0xdde0dc);
                for(int k=1;k<4;k++)
                    Box(s*6.56f,.62f+k*.46f,12,.043f,.024f,24,0x4b565e);
            }else{
                for(int k=0;k<4;k++){
                    float y=.74f+k*.25f,r=k==3?.038f:.018f;
                    Tube(new Vector3(s*6.58f,y,0),new Vector3(s*6.58f,y,24),r,r,0xa6aaac);
                }
            }
            for(int j=0;j<8;j++){
                float z=j*3;
                Box(s*6.58f,acoustic?1.56f:1,z,.095f,acoustic?1.95f:1,.089f,0x68747a);
                Box(s*6.52f,acoustic?1.56f:1,z,.029f,acoustic?1.95f:1,.14f,0xbfc4c4);
                Box(s*6.58f,.665f,z,.25f,.074f,.32f,0x4b5358);
            }
            if((id+s+3)%4==0){
                Box(s*6.11f,1,18,.73f,1.44f,.51f,0xa59f99);
                Box(s*6.11f,1.75f,18,.8f,.06f,.56f,0x645f57);
                for(int j=0;j<9;j++)Box(s*6.11f,.58f+j*.046f,17.732f,.59f,.018f,.03f,0x4e4b44);
                Box(s*6.11f,1.43f,17.726f,.31f,.16f,.028f,Gold,0,12);
            }
        }
    }

    void Overhead(int id)
    {
        // Independent cantilevers leave the central view open.
        for(int s=-1;s<=1;s+=2){
            const float z=9;
            float x=s*5.22f,tip=s==(id%2==0?-1:1)?-s*.37f:s*2.73f;
            Box(x,4.06f,z,.125f,7.55f,.28f,0x8b8175);
            for(int k=-1;k<=1;k+=2){
                Box(x,4.06f,z+k*.15f,.245f,7.55f,.033f,0xabaaa3);
                Box(x,1.23f,z+k*.177f,.245f,1.27f,.022f,0xf1aa39,0,12);
            }
            Box(x,.47f,z,.54f,.48f,.6f,0xbeb7ae,0,5);
            Tube(new Vector3(x,7.41f,z),new Vector3(tip,7.15f,z),.055f,.038f,0x98948a);
            Tube(new Vector3(x,5.39f,z),new Vector3(s*2.91f,7.25f,z),.04f,.036f,0x79746d);
            Tube(new Vector3(x,7.72f,z),new Vector3(tip,7.15f,z),.015f,.013f,Steel);
            for(int k=0;k<6;k++){
                Box(x-s*(.18f+.068f*k),7.39f,z,.039f,.19f,.19f,0x59473b);
                Box(x-s*(.18f+.068f*k),5.53f+.055f*k,z,.04f,.19f,.19f,0x59473b,-s*42);
            }
            if((id+s+2)%3==0){
                Box(s*4.65f,1.68f,z,.1f,3.5f,.13f,Steel);
                Box(s*4.65f,3.23f,z,.49f,1.4f,.35f,Dark);
                for(int j=-1;j<=1;j++){
                    Tube(new Vector3(s*4.65f,3.23f+j*.41f,8.83f),new Vector3(s*4.65f,3.23f+j*.41f,8.75f),.146f,.13f,j==1?0x45ffab:0x191c1c,18,j==1?7:0);
                    Box(s*4.65f,3.4f+j*.41f,8.68f,.33f,.042f,.27f,Dark);
                }
            }
        }
        for(int j=-1;j<=1;j++){
            float x=j*3.2f;
            Box(x,6.68f,9,.038f,1.29f,.054f,Steel);
            for(int m=0;m<5;m++)Box(x,6.99f-m*.058f,9,.138f,.035f,.138f,0x473b30);
            Box(x,6.06f,12,.024f,.023f,24,0x392f2c);
            for(int k=0;k<8;k++){
                float Y(float t)=>6.36f+.42f*Pow((t-21)/12,2);
                float z=9+3*k,y=Y(z);
                Tube(new Vector3(x,y,z),new Vector3(x,Y(z+3),z+3),.013f,.013f,Dark,5);
                if(k%2==1)Box(x,(y+6.06f)*.5f,z,.013f,y-6.06f,.013f,Dark);
            }
        }
    }
}
