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
    void Pipe(Material m,V a,V b,float diameter)
    {
        Part(m,round,(a+b)*.5f,new V(diameter,V.Distance(a,b)*.5f,diameter),Q.FromToRotation(V.up,b-a));
    }

    // A low-sided turned profile, shared by finials, porch rails and lamp.
    Mesh Turned(params Vector2[] profile)
    {
        const int n=12;
        var v=new List<V>();var tri=new List<int>();
        for(int j=0;j<profile.Length;j++)for(int i=0;i<n;i++){
            float t=2*PI*i/n;
            v.Add(new V(Cos(t)*profile[j].x,profile[j].y,Sin(t)*profile[j].x));
            if(j==0)continue;
            int k=j*n+i,b=j*n+(i+1)%n;
            tri.AddRange(new[]{k-n,k,b,b,b-n,k-n});
        }
        var m=new Mesh();m.SetVertices(v);m.SetTriangles(tri,0);m.RecalculateNormals();return m;
    }

    void Pitch(float x,float front,float back,float y,float radius,float rise,bool porch)
    {
        float lip=porch?.27f:.49f;
        float slope=rise/radius,ang=Atan(slope)*Rad2Deg;
        float start=front-lip,end=porch?back:back+.43f;
        float r=radius+lip,length=end-start;
        // Each gable is clad to the actual roof slope.
        int courses=CeilToInt(rise/.149f);
        float dy=rise/courses;
        for(int k=0;k<courses;k++){
            float w=2*radius*(1-k/(float)courses);
            float cy=y+dy*(k+.5f);
            Box(porch?moss:siding,x,cy,front+.06f,w,dy-.002f,.154f);
            if(!porch)Box(siding,x,cy,back-.06f,w,dy-.002f,.154f);
        }
        float peak=y+rise,cyRoof=peak-r*slope*.5f;
        foreach(int s in new[]{-1,1}){
            float cx=x+s*r*.5f,run=r*Sqrt(1+slope*slope);
            float angle=-s*ang;
            Box(tiles,cx,cyRoof+.074f,start+length/2,run+.111f,.112f,length,angle);
            Box(moss,cx,cyRoof-.034f,start+length/2,run,.134f,length-.035f,angle);
            Box(ivory,cx,cyRoof-.048f,start-.01f,run,.196f,.089f,angle);
            Box(zinc,cx,cyRoof+.081f,start-.052f,run+.095f,.06f,.07f,angle);
            Box(moss,cx,cyRoof-.092f,start-.064f,run-.1f,.046f,.036f,angle);
            if(!porch)Box(ivory,cx,cyRoof-.046f,end,run,.166f,.07f,angle);
            int count=porch?11:17;
            for(int j=1;j<count;j++){
                float d=j*r/count;
                Box(ivory,x+s*d,peak-slope*d-.166f,start+.023f,.104f,.135f,.079f,angle+45);
            }
            for(float z=start+.19f;z<end;z+=.54f)
                Box(moss,x+s*(r-.29f),y+(radius-r+.29f)*slope-.15f,z,.61f,.134f,.115f,angle);
            if(porch)continue;
            float edge=x+s*r;
            Pipe(zinc,new V(edge,y-lip*slope,start),new V(edge,y-lip*slope,end),.146f);
            Beam(ivory,new V(x,peak-.94f,front-.12f),new V(x+s*.92f,peak-.92f*slope,front-.12f),.089f);
            Beam(moss,new V(x,peak-1.35f,front-.125f),new V(x+s*.58f,peak-.58f*slope,front-.125f),.078f);
        }
        Pipe(zinc,new V(x,peak+.117f,start-.08f),new V(x,peak+.117f,end),.176f);
        float size=porch?.61f:1;
        var spike=Turned(new(0,-.88f),new(.056f,-.8f),new(.09f,-.71f),new(.054f,-.59f),
            new(.053f,.17f),new(.106f,.22f),new(.068f,.28f),new(.09f,.41f),new(0,.91f));
        Part(ivory,spike,new V(x,peak,start-.093f),V.one*size,Q.identity);
    }

    void Oculus(float x,float y,float z)
    {
        var c=new V(x,y,z);
        Pipe(moss,c,c+V.forward*.084f,1.28f);
        Pipe(ivory,c-V.forward*.034f,c,1.13f);
        Pipe(black,c-V.forward*.043f,c,.969f);
        for(int j=-4;j<=4;j++)
            Box(moss,x,y+j*.097f,z-.076f,2*Sqrt(.225f-j*j*.009409f),.044f,.084f);
    }

    void Stack(float x,float z,float y)
    {
        Box(brick,x,(6.84f+y)/2,z,.875f,y-6.84f,.69f);
        foreach(float dy in new[]{-.42f,-.13f,0})
            Box(brick,x,y+dy,z,1.013f,.114f,.83f);
        Box(zinc,x,y+.066f,z,1.08f,.053f,.86f);
        foreach(int s in new[]{-1,1}){
            V a=new V(x+s*.217f,y+.085f,z);
            Pipe(brick,a,a+V.up*.47f,.313f);
            Pipe(brick,a+V.up*.42f,a+V.up*.51f,.386f);
            Pipe(black,a+V.up*.51f,a+V.up*.52f,.283f);
        }
    }

    void Drain(float x,float z,int s)
    {
        var a=new V(x,.48f,z);var b=new V(x,5.92f,z);
        Pipe(zinc,a,b,.119f);
        Pipe(zinc,a,a+new V(0,-.2f,-.28f),.126f);
        V elbow=b+new V(s*(s>0?.701f:.67f),.26f,.27f);
        Pipe(zinc,b,elbow,.124f);
        Pipe(zinc,elbow,new V(elbow.x,x>0?6.41f:6.17f,elbow.z),.139f);
        for(int i=0;i<5;i++){
            float y=.6f+i*1.31f;
            Box(zinc,x,y,z+.079f,.063f,.039f,.18f);
            Pipe(zinc,new V(x,y,z),new V(x,y+.049f,z),.148f);
        }
    }
}
