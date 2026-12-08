using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using static GuiLian.Riverside.RiversideMesh;

namespace GuiLian.Riverside
{
    internal sealed partial class RiversideLayout
    {
        const float SouthLevel = 1.02f;
        const float MiddleLevel = 2.20f;
        const float MarketLevel = 4.58f;
        const float HallLevel = 5.60f;

        // Outlines run counter-clockwise in village X/Z. A flight replaces an edge of
        // the retaining wall, so the road, opening, stair mesh and ramp share endpoints.
        sealed class Terrace
        {
            internal readonly string Name;
            internal readonly float Level;
            internal readonly List<Vector2> Rim = new();
            internal readonly Dictionary<int, Flight> Stairs = new();

            internal Terrace(string name, float level)
            {
                Name = name;
                Level = level;
            }

            internal Terrace To(float x, float z)
            {
                Rim.Add(new Vector2(x,z));
                return this;
            }

            internal Terrace Stair(string name, float x, float z, float yaw, float width,
                float low, int count, float tread)
            {
                var f = new Flight(name, new Vector2(x,z), yaw, width, low, Level, count, tread);
                Stairs.Add(Rim.Count, f);
                Rim.Add(f.Head - f.Right * (width * .5f));
                Rim.Add(f.Head + f.Right * (width * .5f));
                return this;
            }

            internal bool Contains(Vector2 p)
            {
                bool inside = false;
                for (int i = 0, j = Rim.Count - 1; i < Rim.Count; j = i++)
                {
                    var a = Rim[i];
                    var b = Rim[j];
                    if ((a.y > p.y) != (b.y > p.y) &&
                        p.x < (b.x-a.x) * (p.y-a.y) / (b.y-a.y) + a.x)
                        inside = !inside;
                }
                return inside;
            }
        }

        sealed class Flight
        {
            internal readonly string Name;
            internal readonly Vector2 Head, Foot, Forward, Right;
            internal readonly float Low, High, Width, Run, Tread, Yaw;
            internal readonly int Count;

            internal Flight(string name, Vector2 head, float yaw, float width, float low, float high,
                int count, float tread)
            {
                Name = name;
                Head = head;
                Yaw = yaw;
                Forward = new Vector2(Mathf.Sin(yaw * Mathf.Deg2Rad), Mathf.Cos(yaw * Mathf.Deg2Rad));
                Right = new Vector2(Forward.y, -Forward.x);
                Low = low;
                High = high;
                Count = count;
                Width = width;
                Tread = tread;
                Run = count * tread;
                Foot = head - Forward * Run;
            }

            internal bool Covers(Vector2 p) =>
                Mathf.Abs(Vector2.Dot(p-Foot,Right)) <= Width * .5f + .0001f &&
                Mathf.Abs(Vector2.Dot(p-Foot,Forward) - Run * .5f) <= Run * .5f + .0001f;

            internal float Surface(Vector2 p) =>
                Mathf.Lerp(Low, High, Vector2.Dot(p-Foot, Forward) / Run);
        }

        static readonly Terrace[] Levels =
        {
            new Terrace("南街 · 院巷台地",SouthLevel)
                .To(-31,-23.2f).To(-27.8f,-26).To(-20,-26.9f)
                .Stair("南院短阶",-16.4f,-26.9f,0,3.7f,0,6,.49f)
                .To(-8.1f,-26.9f).Stair("南街石阶",-3.3f,-26.6f,26,4.35f,0,6,.54f)
                .To(4.2f,-27.2f).To(11.5f,-26.95f).To(15.65f,-26.75f).To(18.8f,-24.67f).To(23.4f,-19)
                .To(27.7f,-11.5f).To(31.1f,-.9f).To(32.6f,10.6f).To(30.8f,22.2f)
                .To(27.9f,31.2f).To(27.9f,32).To(22.9f,42).To(15.1f,52.5f)
                .To(9.8f,56.3f).To(-5,55.4f).To(-12.85f,51.7f).To(-14.58f,47.2f)
                .To(-14.9f,36).To(-15.3f,32)
                .Stair("茶岭下阶",-15.3f,29.55f,90,2.82f,0,6,.48f)
                .To(-15.65f,26.5f).To(-15.94f,22.88f)
                .Stair("李家下岭阶",-15.72f,19.6f,128,3.25f,0,6,.56f)
                .To(-16.45f,15.5f).To(-18.25f,12.9f).To(-18.9f,8.1f).To(-22.3f,5.5f)
                .Stair("篾匠巷石阶",-22.3f,2.34f,90,3.75f,0,6,.53f)
                .To(-26.8f,-.75f).To(-29.9f,-1.75f).To(-32.22f,-4.9f)
                .To(-32.22f,-17.9f),

            new Terrace("中街 · 临溪人家",MiddleLevel)
                .To(-4.55f,4.2f).To(-3.4f,2.85f).To(4.35f,2.85f).To(6.6f,5.45f)
                .Stair("中街下阶",11.93f,5.48f,10,4.65f,SouthLevel,7,.59f)
                .To(17.3f,4.8f).To(20.5f,3.15f).To(27.8f,3.15f).To(30.62f,7)
                .To(31.3f,13.75f).To(29.8f,21.65f).To(27.1f,29.8f)
                .To(28,32).To(23,42).To(14.4f,51.45f).To(8.9f,54).To(-7,53)
                .To(-13.6f,49.3f).To(-14.35f,35.9f).To(-14.35f,32.1f)
                .To(-2.55f,31.65f).To(-2.55f,27.35f).To(-5.45f,25.32f)
                .To(-5.95f,18.4f)
                .Stair("李家上岭阶",-5.95f,13.9f,90,3.28f,SouthLevel,7,.56f)
                .To(-5.95f,8.5f),

            new Terrace("北街 · 茶市高台",MarketLevel)
                .To(-14.05f,32.44f).To(-12.6f,31.52f)
                .Stair("茶棚长阶",-3.6f,29.55f,90,3.25f,SouthLevel,22,.47f)
                .To(-3.1f,27.15f).To(2.1f,26.7f).To(5.4f,27.6f)
                .Stair("药草巷石阶",8.2f,27.52f,0,3.6f,MiddleLevel,14,.51f)
                .To(11.85f,27.35f)
                .Stair("望市长阶",15.48f,26.35f,10,4.85f,MiddleLevel,14,.575f)
                .To(18.83f,26.92f)
                .Stair("木桥迎客阶",17.55f,30.13f,-120,4.04f,MiddleLevel,14,.48f)
                .To(19.8f,34.95f).To(20.15f,39.91f).To(16.1f,46.8f)
                .To(11.3f,51.5f).To(2.3f,52.32f).To(-9.9f,51.2f).To(-14.12f,47.3f)
                .To(-14.67f,39.1f),

            new Terrace("北市楼 · 门前石坪",HallLevel)
                .To(-6.72f,43.4f).To(-5.8f,41.39f)
                .Stair("市楼门阶",-2.15f,41.07f,0,3.55f,MarketLevel,6,.48f)
                .To(3.4f,41.5f).To(6.42f,42.29f).To(7.26f,47.55f)
                .To(6.44f,50.15f).To(-5.25f,50.36f).To(-6.8f,48.6f),

            new Terrace("南门 · 晒谷台",.68f)
                .To(-29.8f,-36).To(-28.5f,-38.1f)
                .Stair("晒谷小阶",-22.35f,-38.1f,0,2.8f,0,4,.5f)
                .To(-18.15f,-37.3f).To(-17.21f,-35.85f).To(-17.93f,-29.84f)
                .To(-26.3f,-29.92f).To(-29.87f,-31.52f),
            new Terrace("染坊 · 临水晒台",1.70f)
                .To(7.97f,-20.95f).To(10,-22.78f)
                .Stair("染坊小阶",13.34f,-22.9f,-5,2.88f,SouthLevel,4,.5f)
                .To(16.38f,-22.9f).To(18.87f,-21.46f).To(19.25f,-16.76f)
                .To(17.45f,-14.78f).To(10.24f,-14.09f).To(8.05f,-15.27f),
            new Terrace("河埠 · 望水台",1.70f)
                .To(14.98f,-6.64f).To(16.2f,-7.7f)
                .Stair("河埠小阶",19.04f,-7.79f,0,2.85f,SouthLevel,4,.51f)
                .To(23.2f,-8.32f).To(25.16f,-6.21f).To(25.7f,-1.1f)
                .To(23.95f,.26f).To(17.35f,.52f).To(15.1f,-1.2f)
        };

        static readonly Flight[] Flights = Levels.SelectMany(t => t.Stairs.Values).ToArray();
        static Flight Steps(string name) => Flights.Single(s => s.Name == name);

        static float VillageHeight(Vector2 p)
        {
            foreach (Flight f in Flights)
                if (f.Covers(p)) return f.Surface(p);
            float level = 0;
            foreach (var t in Levels)
                if (t.Level > level && t.Contains(p)) level = t.Level;
            return level;
        }

        static Vector3 Point(Vector2 p, float y) => P(p.x,y,p.y);
    }
}
