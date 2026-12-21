using System.Collections.Generic;
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering.HighDefinition;
using static UnityEngine.Mathf;
using V = UnityEngine.Vector3;
using Q = UnityEngine.Quaternion;
using R = UnityEngine.Random;

public partial class ArrivalBuilder
{
    void Entrance()
    {
        Group("Porch");
        Hit(1.4f,.26f,1.62f,3.62f,.52f,2.76f);
        Hit(1.4f,1.86f,2.91f,1.99f,2.68f,.33f);
        Box(brick,1.4f,.21f,1.62f,3.52f,.43f,2.61f);
        Box(moss,1.4f,.397f,1.62f,3.6f,.166f,2.7f);
        for(int j=0;j<16;j++)
            Box(deck,1.4f,.496f,.318f+.172f*j,3.66f,.049f,.167f);
        for(int i=0;i<3;i++){
            float h=.13f*(3-i),z=.06f-i*.36f;
            Hit(1.4f,h/2,z,2.46f,h,.36f);
            Box(moss,1.4f,(h-.04f)/2,z+.018f,2.398f,h-.04f,.32f);
            foreach(int s in new[]{-1,1}){
                Box(deck,1.4f,h-.023f,z-.012f+s*.092f,2.474f,.046f,.18f);
                for(int j=0;j<3;j++)
                    Box(zinc,.322f+j*1.078f,h+.001f,z+s*.094f,.017f,.004f,.017f);
            }
        }
        var baluster=Turned(new(.051f,0),new(.051f,.061f),new(.032f,.128f),new(.024f,.279f),
            new(.051f,.308f),new(.058f,.375f),new(.033f,.424f),new(.026f,.61f),new(.054f,.67f),new(.054f,.73f));
        var post=Turned(new(.13f,0),new(.13f,.1f),new(.084f,.17f),new(.084f,.28f),new(.109f,.35f),
            new(.097f,.44f),new(.069f,.56f),new(.087f,1.12f),new(.117f,1.19f),new(.086f,1.29f),new(.134f,1.36f));
        foreach(int s in new[]{-1,1}){
            float x=1.4f+s*1.59f;
            Hit(x,1.1f,1.58f,.24f,2.2f,2.58f);
            foreach(float z in new[]{.438f,2.83f}){
                Box(moss,x,1,z,.234f,.96f,.234f);
                Box(ivory,x,1.456f,z,.29f,.081f,.29f);
                Box(ivory,x,.592f,z,.287f,.147f,.287f);
                Part(ivory,post,new V(x,1.49f,z),V.one,Q.identity);
                Box(moss,x,3.03f,z,.245f,.381f,.245f);
                Box(ivory,x,2.876f,z,.293f,.092f,.293f);
                Box(ivory,x,3.17f,z,.353f,.158f,.353f);
            }
            Box(moss,x,1.398f,1.636f,.14f,.087f,2.243f);
            Box(deck,x,1.463f,1.636f,.177f,.057f,2.248f);
            Box(moss,x,.614f,1.636f,.113f,.114f,2.243f);
            for(int i=1;i<=11;i++)Part(ivory,baluster,new V(x,.65f,.536f+i*.182f),V.one,Q.identity);
            Box(moss,x,3.28f,1.51f,.212f,.167f,2.91f);
            foreach(var dir in new[]{V.forward,V.left*s}){
                var p=new V(x,2.49f,.438f);
                for(int k=0;k<6;k++){
                    float a=k*PI/12,b=(k+1)*PI/12;
                    V Arch(float t)=>p+V.up*(.74f*Sin(t))+dir*(.784f*(1-Cos(t)));
                    Beam(ivory,Arch(a),Arch(b),.097f);
                }
                Beam(moss,p+V.up*.279f,p+V.up*.761f+dir*.528f,.077f);
            }
        }
        Box(moss,1.4f,3.293f,.427f,3.63f,.16f,.237f);
        Box(ivory,1.4f,3.348f,.268f,3.79f,.078f,.104f);
        Box(deck,1.4f,3.387f,1.628f,3.53f,.094f,2.739f);
        Pitch(1.4f,.22f,2.98f,3.434f,1.76f,.705f,true);
        for(int j=-4;j<=4;j++){
            float t=j*.278f;
            Beam(ivory,new V(1.4f,3.423f,.117f),new V(1.4f+t,3.957f-.358f*Abs(t),.117f),.043f);
        }
        Lantern();
        FrontDoor();
    }

    void Lantern()
    {
        V p=new V(1.4f,3.042f,1.15f);
        var lantern=Turned(new(0,-.154f),new(.083f,-.135f),new(.111f,.019f),new(.102f,.107f),new(0,.13f));
        Part(warm,lantern,p,V.one,Q.identity);
        var hood=Turned(new(.143f,.108f),new(.143f,.12f),new(.077f,.184f),new(.044f,.193f),new(.031f,.239f),new(.017f,.254f));
        Part(zinc,hood,p,V.one,Q.identity);
        Pipe(zinc,p+V.up*.223f,p+V.up*.315f,.034f);
        Pipe(zinc,p-V.up*.163f,p-V.up*.129f,.189f);
        for(int j=0;j<6;j++){
            V dir=Q.Euler(0,60*j,0)*V.forward;
            Pipe(zinc,p+dir*.088f-V.up*.149f,p+dir*.127f+V.up*.114f,.014f);
        }
    }

    void Panel(float x,float y,float w,float h)
    {
        // Mitered, stepped moulding around a sunken field.
        var v=new List<V>();var tris=new List<int>();
        foreach(var level in new Vector2[]{new(0,0),new(.009f,.012f),new(.017f,.013f),new(.025f,.026f),
            new(.037f,.026f),new(.055f,-.009f),new(.064f,-.013f),new(.082f,.001f)}){
            float a=w*.5f-level.x,b=h*.5f-level.x,z=2.702f-level.y;
            int k=v.Count;
            v.Add(new V(x-a,y-b,z));v.Add(new V(x-a,y+b,z));v.Add(new V(x+a,y+b,z));v.Add(new V(x+a,y-b,z));
            if(k==0)continue;
            for(int i=0;i<4;i++){
                int j=k+i,t=k+(i+1)%4;
                tris.AddRange(new[]{j-4,t-4,j,j,t-4,t});
            }
        }
        var mesh=new Mesh();mesh.SetVertices(v);mesh.SetTriangles(tris,0);mesh.RecalculateNormals();
        Part(oak,mesh,V.zero,V.one,Q.identity);
        Box(oak,x,y,2.724f,w-.161f,h-.161f,.046f);
    }

    void FrontDoor()
    {
        const float x=1.26f;
        Box(black,1.4f,1.84f,2.866f,1.98f,2.696f,.133f);
        Box(oak,x,1.696f,2.758f,1.274f,2.289f,.08f);
        foreach(int s in new[]{-1,1}){
            float mid=x+s*.281f;
            Box(oak,x+s*.566f,1.695f,2.71f,.138f,2.291f,.023f);
            Panel(mid,1.037f,.468f,.782f);
            Panel(mid,2.204f,.468f,1.018f);
            Box(moss,1.4f+s*.928f,1.851f,2.833f,.18f,2.703f,.324f);
            Box(ivory,1.4f+s*.928f,1.838f,2.648f,.101f,2.646f,.057f);
            Box(ivory,1.4f+s*.994f,1.838f,2.651f,.021f,2.646f,.045f);
            Box(moss,1.4f+s*.934f,.692f,2.653f,.201f,.313f,.126f);
        }
        Box(oak,x,1.695f,2.71f,.099f,2.29f,.024f);
        foreach(float y in new[]{.594f,1.556f,2.78f})
            Box(oak,x,y,2.707f,.995f,y==1.556f?.215f:.085f,.019f);
        Box(moss,1.4f,3.169f,2.787f,2.169f,.127f,.378f);
        Box(ivory,1.4f,3.104f,2.706f,1.949f,.044f,.22f);
        Box(deck,1.4f,.549f,2.776f,1.836f,.067f,.37f);
        Box(pane,1.4f,2.994f,2.755f,1.697f,.233f,.057f);
        Box(moss,1.4f,2.862f,2.711f,1.704f,.072f,.133f);
        Box(rainGlass,2.104f,1.692f,2.709f,.255f,2.174f,.003f);
        Box(pane,2.104f,1.692f,2.743f,.285f,2.193f,.06f);
        Box(moss,1.934f,1.697f,2.717f,.065f,2.29f,.14f);
        for(int i=0;i<6;i++){
            Box(ivory,2.103f,.903f+i*.346f,2.701f,.267f,.024f,.033f);
            Box(ivory,.75f+i*.26f,2.989f,2.694f,.026f,.197f,.029f);
        }
        for(int j=0;j<3;j++){
            float y=.851f+j*.839f;
            Box(zinc,1.833f,y,2.692f,.122f,.099f,.016f);
            Pipe(bronze,new V(1.889f,y-.065f,2.677f),new V(1.889f,y+.065f,2.677f),.032f);
        }
        // Escutcheon, spindle, brass grip and keyhole.
        Part(bronze,ball,new V(.716f,1.553f,2.689f),new V(.095f,.315f,.027f),Q.identity);
        Pipe(bronze,new V(.716f,1.6f,2.69f),new V(.716f,1.6f,2.62f),.048f);
        Part(bronze,ball,new V(.716f,1.6f,2.601f),new V(.097f,.097f,.081f),Q.identity);
        Pipe(black,new V(.716f,1.506f,2.669f),new V(.716f,1.506f,2.684f),.019f);
        Box(black,.716f,1.489f,2.672f,.009f,.032f,.008f);
        Box(bronze,x,1.552f,2.684f,.41f,.119f,.025f);
        Box(black,x,1.55f,2.667f,.352f,.065f,.015f);
        Box(bronze,x,1.563f,2.659f,.334f,.047f,.014f);
        Box(bronze,x,.624f,2.672f,1.157f,.112f,.011f);
        foreach(int s in new[]{-1,1}){
            foreach(float y in new[]{.589f,.661f})
                Pipe(zinc,new V(x+s*.549f,y,2.66f),new V(x+s*.549f,y,2.673f),.016f);
            foreach(float y in new[]{1.515f,1.59f})
                Pipe(zinc,new V(x+s*.189f,y,2.662f),new V(x+s*.189f,y,2.679f),.011f);
        }
        Pipe(bronze,new V(x-.056f,2.251f,2.635f),new V(x+.056f,2.251f,2.635f),.037f);
        Part(bronze,ball,new V(x,2.205f,2.68f),new V(.114f,.226f,.057f),Q.identity);
        for(int j=0;j<20;j++){
            V Ring(int k)=>new V(x+.083f*Cos(k*PI/10),2.163f+.091f*Sin(k*PI/10),2.625f+.017f*Sin(k*PI/10));
            Pipe(bronze,Ring(j),Ring(j+1),.018f);
        }
        Box(bronze,2.637f,2.257f,2.943f,.29f,.33f,.063f);
        Box(black,2.637f,2.257f,2.902f,.266f,.307f,.022f);
        Box(ivory,2.637f,2.354f,2.886f,.127f,.025f,.014f);
        Beam(ivory,new V(2.689f,2.354f,2.886f),new V(2.601f,2.152f,2.886f),.025f);
        Box(ivory,2.637f,2.248f,2.886f,.075f,.02f,.013f);
    }
}
