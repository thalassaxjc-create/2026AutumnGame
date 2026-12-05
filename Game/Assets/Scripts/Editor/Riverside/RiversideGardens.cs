using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;
using static GuiLian.Riverside.RiversideModels;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        static void BambooClump(RiversideMesh m,int seed)
        {
            var rand=new System.Random(230+seed);
            float R(float lo,float hi)=>Mathf.Lerp(lo,hi,(float)rand.NextDouble());
            for(int j=0;j<7;j++)
            {
                float a=j*2.4f,r=R(0,1.85f),height=R(4.2f,7.15f);
                var foot=P(Mathf.Cos(a)*r,0,Mathf.Sin(a)*r);
                var lean=P(R(-.38f,.38f),height,R(-.35f,.35f));
                int green=j%3==0?0x78a55c:0x659854;
                m.Rod(foot,foot+lean,.17f,.11f,green,8);
                for(int k=1;k<=7;k++)
                {
                    Vector3 p=foot+lean*(k/8f);
                    m.Rod(p,p+Vector3.up*.07f,.19f-k*.006f,.18f-k*.006f,0xb5c670,8);
                    if(k<4)continue;
                    float bearing=2.4f*k+j*.85f;
                    Vector3 reach=P(Mathf.Cos(bearing),.41f,Mathf.Sin(bearing))*(k==7?.53f:.90f);
                    m.Rod(p,p+reach,.044f,.021f,0x91a65a,5);
                    for(int i=0;i<5;i++)
                    {
                        Vector3 source=p+reach*(.34f+.12f*i);
                        float t=bearing+(i%2==0?.82f:-.82f);
                        Vector3 longAxis=P(Mathf.Cos(t),-.35f,Mathf.Sin(t))*(.62f+.07f*i);
                        Vector3 wide=P(-Mathf.Sin(t),0,Mathf.Cos(t))*.155f;
                        Vector3 mid=source+longAxis*.47f+Vector3.up*.10f;
                        m.Top(source,mid+wide,source+longAxis,mid,0xb8cc69);
                        m.Top(source,mid,source+longAxis,mid-wide,0x92b55b);
                    }
                }
            }
        }

        static void Verge(RiversideMesh m,int seed)
        {
            var r=new System.Random(85+seed);
            float R(float a,float b)=>Mathf.Lerp(a,b,(float)r.NextDouble());
            for(int i=0;i<10;i++)
            {
                Vector3 p=P(R(-1.75f,1.75f),.07f,R(-.72f,.72f));
                float s=R(.25f,.72f);
                if(i%4==0) m.Rock(p,P(s*1.3f,s*.72f,s),0xa9ac94,i+seed,7);
                else
                {
                    m.Rock(p+Vector3.up*(s*.25f),P(s,.79f*s,s*.86f),i%3==0?0x9eb45e:0x779c60,i,7);
                    for(int k=0;k<5;k++)
                    {
                        float a=k*2.4f+i; Vector3 end=p+P(Mathf.Cos(a)*s,s*R(.6f,1.12f),Mathf.Sin(a)*s);
                        var across=P(-Mathf.Sin(a),0,Mathf.Cos(a))*.085f;
                        m.Top(p-across,p+across,end,0xadbd68);
                    }
                }
            }
        }

        static readonly Vector2[] GardenClumps={new(-38.8f,-24.7f),new(-40.8f,-21.7f),new(-62.4f,-3),new(-66,.2f),new(-65,3.1f),
                new(-60.8f,2.4f),new(-24.2f,14.8f),new(-29.2f,12.6f),new(-36.5f,-22.0f),new(-20.8f,13.4f),
                new(-16,43.6f),new(-18.3f,46),new(-15.5f,49)};
        static readonly Vector2[] GardenVerges={new(-33,-25),new(-31.2f,-22),new(-30,-28),new(-4.9f,-24.8f),new(3,-20.4f),new(7,-27.6f),
                new(10.3f,-22.5f),new(17,-24),new(23,-17),new(26,-12),new(24,-4),new(28.8f,2),
                new(30,11),new(31,16.3f),new(25,26),new(17.8f,25.9f),new(13.4f,28),
                new(6.2f,27.3f),new(4.2f,18.6f),new(-5.8f,17.2f),new(-9.4f,27.2f),new(-13.8f,29.8f),
                new(-15.6f,13.1f),new(-11.8f,11.7f),new(5.3f,.95f),new(1.4f,3.2f),new(-4.7f,-4.3f),
                new(-7.4f,-21.3f),new(-23.1f,6.7f),new(-19.2f,10.8f),new(36.1f,43.5f),new(44,47.7f)};

        void GardenEdges(Transform parent)
        {
            for(int i=0;i<GardenClumps.Length;i++)
            {
                int variant=i%3;
                Block(parent,"院旁风竹 "+(i+1).ToString("00"),"GardenBamboo"+variant,At(GardenClumps[i]),m=>BambooClump(m,variant),i*71f);
            }
            for(int i=0;i<GardenVerges.Length;i++)
            {
                int variant=i%4;
                Block(parent,"草石花境 "+(i+1).ToString("00"),"StoneVerge"+variant,At(GardenVerges[i]),m=>Verge(m,variant),i*39f);
            }
            Vector2[] gardens={new(-35,-21),new(-11,-28.8f),new(-15,15),new(22.5f,0)};
            for(int i=0;i<gardens.Length;i++)
            {
                Block(parent,"菜圃竹篱 "+(i+1),"KitchenGarden",At(gardens[i]),m=>{
                    m.Box(P(0,.03f,0),P(4,.08f,1.70f),0x9b956d);
                    for(int line=0;line<2;line++)
                        for(int j=0;j<7;j++) m.Rock(P(j*.50f-1.5f,.16f,line*.64f-.32f),P(.28f,.42f,.25f),
                            j%3==0?0x95af61:0x789656,j+line,5);
                    for(int j=-2;j<=2;j++) m.Rod(P(j,0,.89f),P(j,.83f,.89f),.051f,.044f,Wood,5);
                    for(int j=1;j<=2;j++) m.Rod(P(-2.12f,j*.32f,.87f),P(2.12f,j*.32f,.87f),.043f,.045f,0xb39a64,5);
                },i*29-16);
            }
            // The shallow risers share the street grade. The smooth walkable terrace underneath
            // lets the same controller and companion travel uphill in both directions.
            for(int i=0;i<7;i++)
            {
                float z=15.2f+i*.95f, x=Mathf.Lerp(12.8f,14.2f,(z-12)/10);
                Block(parent,"中街石级 "+(i+1),"MarketStep",At(x,z,.11f),m=>{
                    for(int k=0;k<3;k++)
                        m.Box(P((k-1)*1.25f,-.036f,0),P(1.21f,.12f,.55f),k%2==0?0xd0c9b5:0xc0bca9);
                },8);
            }
        }
    }
}
