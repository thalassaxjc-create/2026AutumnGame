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

        static readonly Vector2[] GardenClumps={new(-38.8f,-24.7f),new(-40.8f,-21.7f),new(-62.4f,-3),new(-66,.2f),new(-65,3.1f),
                new(-60.8f,2.4f),new(-24.2f,14.8f),new(-29.2f,12.6f),new(-36.5f,-22.0f),new(-20.8f,13.4f),
                new(-16,43.6f),new(-18.3f,46),new(-15.5f,49)};
        static readonly Vector2[] GardenVerges={new(-36.5f,-26.7f),new(-23.5f,-19.8f),new(-33.28f,-30.8f),new(-6.4f,-24.75f),new(4.69f,-20.85f),new(7f,-27.35f),
                new(9.57f,-21.22f),new(16.8f,-23.88f),new(23,-17),new(26,-12),new(24.43f,-3.75f),new(28.8f,2),
                new(30,11),new(30.1f,16.3f),new(25,26),new(19.73f,24.68f),new(5.11f,28.92f),
                new(5.27f,25.98f),new(4.2f,18.6f),new(-4.84f,17.7f),new(-11.35f,26.98f),new(-12.44f,32.06f),
                new(-15.6f,13.1f),new(-11.8f,11.7f),new(5.3f,2.45f),new(2.97f,3.65f),new(-4.7f,-4.3f),
                new(-5.73f,-23.68f),new(-23.1f,6.7f),new(-19.2f,10.8f),new(36.1f,43.5f),new(44,47.7f)};

        static readonly Vector2[] KitchenGardens={new(-43.24f,-17.1f),new(-12.2f,-34.9f),new(-14,12.9f),new(20f,1.89f)};

        void GardenEdges(Transform parent)
        {
            for(int i=0;i<GardenClumps.Length;i++)
            {
                int variant=i%3;
                Block(parent,"院旁风竹 "+(i+1).ToString("00"),"GardenBamboo"+variant,BambooBase(GardenClumps[i]),m=>BambooClump(m,variant),i*71f);
            }
            for(int i=0;i<GardenVerges.Length;i++)
            {
                int variant=i%4;
                Block(parent,"草石花境 "+(i+1).ToString("00"),"StoneVerge"+variant,At(GardenVerges[i]),null,i*39f);
            }
            for(int i=0;i<KitchenGardens.Length;i++)
            {
                Block(parent,"菜圃竹篱 "+(i+1),"KitchenGarden",At(KitchenGardens[i]),m=>{
                    m.Box(P(0,.03f,0),P(4,.08f,1.70f),0x9b956d);
                    for(int line=0;line<2;line++)
                        for(int j=0;j<7;j++) m.Rock(P(j*.50f-1.5f,.16f,line*.64f-.32f),P(.28f,.42f,.25f),
                            j%3==0?0x95af61:0x789656,j+line,5);
                    for(int j=-2;j<=2;j++) m.Rod(P(j,0,.89f),P(j,.83f,.89f),.051f,.044f,Wood,5);
                    for(int j=1;j<=2;j++) m.Rod(P(-2.12f,j*.32f,.87f),P(2.12f,j*.32f,.87f),.043f,.045f,0xb39a64,5);
                },i*29-16);
            }
        }
    }
}
