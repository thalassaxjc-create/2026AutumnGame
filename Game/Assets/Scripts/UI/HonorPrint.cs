using UnityEngine;
using UnityEngine.UI;
using Honor = WorkshopOrder.Honor;

// Small woodblock illustrations. The muted proof and the full colour print share
// exactly the same drawing, including the impression animation on HandbookInk.
internal readonly struct HonorPrint
{
    readonly VertexHelper mesh;
    readonly Vector2 origin;
    readonly float scale;
    readonly Color32 ink, paper, ochre, wood, red, jade, indigo, gold;

    HonorPrint(VertexHelper mesh, Rect bounds, bool earned)
    {
        this.mesh = mesh;
        scale = Mathf.Min(bounds.width,bounds.height) / 100f;
        origin = bounds.center - new Vector2(50,50) * scale;
        ink    = earned ? new(60,42,32,255)    : new(120,101,75,255);
        paper  = earned ? new(255,244,211,255) : new(245,237,215,255);
        ochre  = earned ? new(226,157,75,255)  : new(219,196,159,255);
        wood   = earned ? new(152,79,42,255)   : new(164,142,112,255);
        red    = earned ? new(184,56,34,255)   : new(174,130,97,255);
        jade   = earned ? new(51,114,90,255)   : new(147,151,119,255);
        indigo = earned ? new(44,68,80,255)    : new(123,122,105,255);
        gold   = earned ? new(255,208,96,255)  : new(234,213,171,255);
    }

    internal static void Draw(VertexHelper mesh, Rect rect, Honor id, bool earned, float shine)
    {
        var print = new HonorPrint(mesh,rect,earned);
        print.Impression(id, earned, shine);
    }

    // Coordinates are in a square, with the origin at the lower left.
    void Point(float x,float y,Color32 c) =>
        mesh.AddVert(origin + new Vector2(x,y)*scale,c,Vector2.zero);

    void Tri(Color32 c,float x,float y,float a,float b,float u,float v)
    {
        int i = mesh.currentVertCount;
        Point(x,y,c); Point(a,b,c); Point(u,v,c);
        mesh.AddTriangle(i,i+1,i+2);
    }

    void Quad(Color32 c,float x,float y,float a,float b,float u,float v,float e,float f)
    {
        int i = mesh.currentVertCount;
        Point(x,y,c); Point(a,b,c); Point(u,v,c); Point(e,f,c);
        mesh.AddTriangle(i,i+1,i+2);
        mesh.AddTriangle(i+2,i+3,i);
    }

    void RectFill(Color32 c,float x,float y,float w,float h) =>
        Quad(c,x,y,x,y+h,x+w,y+h,x+w,y);

    void Stroke(Color32 c,float w,float x,float y,float u,float v)
    {
        var d = new Vector2(v-y,x-u).normalized*(w*.5f);
        Quad(c,x+d.x,y+d.y,x-d.x,y-d.y,u-d.x,v-d.y,u+d.x,v+d.y);
    }

    void Curve(Color32 c,float w,float x,float y,float a,float b,float u,float v)
    {
        float px = x, py = y;
        for (int j=1; j<=10; j++)
        {
            float t = j*.1f, s = 1-t;
            float tx = s*s*x + 2*s*t*a + t*t*u, ty = s*s*y + 2*s*t*b + t*t*v;
            Stroke(c,w,px,py,tx,ty);
            px = tx; py = ty;
        }
    }

    void Oval(Color32 c,float x,float y,float rx,float ry)
    {
        int i = mesh.currentVertCount;
        Point(x,y,c);
        for (int n=0; n<20; ++n)
        {
            float t = n * (-Mathf.PI/10f);
            Point(x + rx*Mathf.Cos(t),y + ry*Mathf.Sin(t),c);
        }
        for (int n=0; n<20; ++n)
            mesh.AddTriangle(i,i+1+n,i+1+(n+1)%20);
    }

    void Glint(Color32 c,float x,float y,float size)
    {
        float a = size*.27f, w = size*.82f;
        Quad(c,x,y-size,x-a,y,x,y+size,x+a,y);
        Quad(c,x-w,y,x,y+a,x+w,y,x,y-a);
    }

    void Leaf(float x,float y,float u,float v)
    {
        float mx = Mathf.Lerp(x,u,.4f), my = Mathf.Lerp(y,v,.4f);
        float dx = (y-v)*.19f, dy = (u-x)*.19f;
        Tri(jade,x,y,mx+dx,my+dy,u,v);
        Tri(indigo,x,y,mx-dx*.8f,my-dy*.8f,u,v);
    }

    void Tile(Color32 c,float edge)
    {
        const float cut=8;
        float a=edge,b=100-edge;
        Quad(c,a,a+cut,a+cut,a,b-cut,a,b,a+cut);
        RectFill(c,a,a+cut,b-a,b-a-cut*2);
        Quad(c,a,b-cut,a+cut,b,b-cut,b,b,b-cut);
    }

    void Impression(Honor id,bool earned,float shine)
    {
        Tile(earned ? red : new Color32(146,121,82,130),1);
        Tile(paper,earned ? 4 : 2.6f);
        if (earned)
        {
            Tile(ochre,5.6f);
            Tile(paper,6.8f);
        }
        // Shadows sit below the objects, rather than following the icon border.
        Oval(new Color32(135,86,41,32),50,19,30,4);
        switch (id)
        {
            case Honor.NoMiss: Shuttle(); break;
            case Honor.LacquerMaster: Lacquer(); break;
            case Honor.Entrepreneur: Coins(); break;
            case Honor.BambooSuspect: Grove(); break;
            case Honor.Fighter: Fist(); break;
            case Honor.Ghostwriter: Review(); break;
            case Honor.Human: Certificate(); break;
            case Honor.Outdone: Hound(); break;
            case Honor.Teacher: PaperScreen(); break;
            case Honor.Apprentice: DryingRack(); break;
            case Honor.Artisan: Workshop(); break;
            case Honor.Master: Craftsman(); break;
            case Honor.PerfectSilk: Silk(); break;
            case Honor.Centered: Blade(); break;
            case Honor.Diagnosis: Eye(); break;
            case Honor.Repair: Needle(); break;
            case Honor.Equipped: Toolkit(); break;
            case Honor.Penniless: Purse(); break;
        }
        if (shine <= 0) return;
        Tile(new Color32(255,218,124,(byte)(115*shine)),3);
        var spark = new Color32(255,182,44,(byte)(255*shine));
        Glint(spark,9,88,7+8*shine);
        Glint(spark,92,12,5+6*shine);
    }

    void Shuttle()
    {
        Curve(jade,3,12,49,44,7,80,32);
        Curve(jade,3,80,32,97,53,60,51);
        Quad(ink,14,26,36,63,86,77,59,39);
        Quad(wood,19,30,38,60,81,73,57,41);
        Quad(ochre,19,30,38,60,81,73,54,56);
        Stroke(ink,14,35,44,62,60);
        Stroke(paper,9,36,45,61,59);
        for (int i=0;i<4;i++) Stroke(gold,2,38+5*i,51+3*i,42+5*i,42+3*i);
        Glint(red,24,72,11);
        Glint(ochre,36,79,5);
    }

    void Lacquer()
    {
        // Lacquer bowl and a laden flat brush, with a bead still on the heel.
        Oval(ink,38,25,22,10);
        Quad(ink,15,42,61,42,59,24,17,24);
        Quad(red,18,40,58,40,56,24,20,24);
        Oval(red,38,25,18,7);
        Oval(ink,38,42,23,9);
        Oval(red,38,42,19,6);
        Curve(gold,2,24,42,28,46,38,45);
        Stroke(ink,10,57,59,81,82);
        Stroke(ochre,5,57,59,81,82);
        Quad(ink,39,58,54,73,71,56,56,42);
        Quad(ochre,43,59,52,67,65,54,56,46);
        Stroke(red,9,43,55,55,45);
        Stroke(jade,5,54,70,68,56);
        Oval(red,55,39,3,5);
    }

    void Coin(float x,float y)
    {
        Oval(ink,x,y,16,16);
        Oval(ochre,x,y,14,14);
        Oval(gold,x,y+1,11,11);
        RectFill(wood,x-6,y-6,12,12);
        RectFill(ink,x-4,y-4,8,8);
        Glint(paper,x-7,y+9,4);
    }

    void Coins()
    {
        Curve(indigo,3,47,50,43,67,57,79);
        Leaf(48,65,22,75); Leaf(50,68,74,81);
        for (int i=0;i<4;i++)
        {
            float x = 39+i%2*3, y = 25+i*8;
            Oval(ink,x,y,22,8);
            Oval(ochre,x,y+1,20,6);
            Oval(gold,x,y+3,20,4);
            Stroke(wood,2,x+9,y-3,x+9,y+3);
        }
        Coin(67,34);
        Glint(red,78,59,8);
    }

    void Cane(float x,float lean,float y,float top)
    {
        Stroke(indigo,12,x,y,x+lean,top);
        Stroke(jade,8,x-1,y,x+lean-1,top);
        Stroke(gold,1.8f,x-3,y,x+lean-3,top);
        for (int i=0;i<3;i++)
        {
            float u = .16f+i*.33f;
            Stroke(ochre,2,x+lean*u-7,Mathf.Lerp(y,top,u),x+lean*u+6,Mathf.Lerp(y,top,u)+1);
        }
    }

    void Grove()
    {
        Oval(indigo,48,41,24,22);
        Oval(paper,43,46,8,7); Oval(ink,40,46,3,4);
        Oval(paper,62,46,7,7); Oval(ink,59,46,3,4);
        Cane(24,8,18,84); Cane(72,-5,16,80);
        Leaf(31,68,54,79); Leaf(30,69,48,57); Leaf(28,68,13,53);
        Leaf(69,62,85,73); Leaf(70,59,87,44);
        Leaf(42,18,14,37); Leaf(38,17,44,35); Leaf(47,17,68,33);
    }

    void Fist()
    {
        Quad(ink,29,52,72,52,65,21,38,20);
        Quad(ochre,32,51,69,51,62,24,40,23);
        for (int i=0;i<4;i++)
        {
            float x=31+i*12, y=i==1 ? 70 : i==2 ? 67 : i==0 ? 64 : 60;
            Stroke(ink,15,x,y,x+2,45);
            Oval(ink,x,y,7.5f,8);
            Stroke(ochre,10,x,y,x+2,45);
            Oval(ochre,x,y,5,5);
            Oval(gold,x-1,y,3,2);
        }
        Quad(ink,26,48,33,60,60,52,53,38);
        Quad(ochre,29,46,34,57,56,50,52,41);
        Quad(red,31,37,69,33,66,17,34,20);
        Stroke(gold,3,34,23,68,30);
        Stroke(red,3,17,65,23,59); Stroke(red,3,69,80,65,73);
        Stroke(red,3,82,70,76,66);
    }

    void Review()
    {
        RectFill(wood,21,21,48,54); RectFill(gold,24,24,42,48);
        RectFill(paper,26,28,38,40);
        Stroke(indigo,6,16,74,72,74); Stroke(indigo,6,16,22,72,22);
        for (int i=0;i<5;i++) Glint(red,30+7*i,61,4);
        for (int i=0;i<3;i++) Stroke(wood,2,30,50-7*i,49-3*i,50-7*i);
        Stroke(ink,8,58,46,80,83); Stroke(ochre,4,58,46,80,83);
        Tri(ink,50,28,51,48,64,44); Stroke(jade,6,54,51,65,45);
        Oval(red,48,29,4,2);
    }

    void Certificate()
    {
        RectFill(indigo,15,27,69,48); RectFill(gold,19,31,61,40);
        RectFill(paper,21,33,57,36);
        Oval(wood,36,56,8,8);
        Quad(jade,24,39,29,48,42,48,48,39);
        Stroke(ink,3,50,60,72,60);
        Stroke(wood,2,50,53,66,53);
        Tri(red,56,18,62,38,69,33); Tri(red,77,18,64,34,72,40);
        Oval(red,66,38,12,12);
        Stroke(paper,3,59,38,65,33); Stroke(paper,3,64,33,73,43);
    }

    void Hound()
    {
        Tri(wood,21,81,24,45,48,62); Tri(wood,79,81,53,62,76,43);
        Tri(red,25,73,27,54,38,61); Tri(red,75,73,61,60,72,54);
        Oval(ink,50,48,30,24); Oval(ochre,50,49,28,22);
        Oval(paper,50,40,21,13);
        Oval(ink,37,53,3,4); Oval(ink,63,53,3,4);
        Oval(ink,50,45,6,4); Oval(red,50,34,4,6);
        Curve(ink,2,40,38,46,34,50,42); Curve(ink,2,50,42,54,34,60,38);
        Stroke(red,5,35,28,65,28);
        Oval(wood,50,24,9,9); Oval(gold,50,24,7,7); Glint(red,50,24,5);
        Glint(jade,50,80,7);
    }

    void PaperScreen()
    {
        // A damp sheet in the two handles of the dipping screen.
        for (int i=0;i<3;i++)
            Curve(jade,2,15+i*6,28-i*5,40,18-i*4,85-i*6,31-i*5);
        Quad(ink,12,34,24,67,76,67,88,34);
        Quad(ochre,16,36,26,64,74,64,84,36);
        Quad(paper,23,40,30,60,70,60,77,40);
        for (int i=0;i<5;i++) Stroke(gold,1.2f,31,42+i*3,66,42+i*3);
        Stroke(wood,5,21,48,14,48); Stroke(wood,5,79,48,86,48);
        Oval(red,66,46,4,4); Glint(jade,36,76,9); Glint(ochre,52,73,5);
    }

    void DryingRack()
    {
        Stroke(ink,5,21,17,27,83); Stroke(ink,5,78,17,72,83);
        Stroke(wood,6,14,72,86,72);
        RectFill(wood,30,30,40,39); RectFill(ochre,32,33,36,36);
        for (int i=0;i<7;i++) Stroke(gold,1.5f,32,36+i*5,68,36+i*5);
        for (int i=0;i<3;i++) Stroke(paper,2,37+i*13,32,37+i*13,71);
        Stroke(red,4,29,32,71,32);
        Leaf(18,17,39,28); Leaf(19,17,12,35);
    }

    void Workshop()
    {
        RectFill(wood,24,22,52,36); RectFill(gold,28,25,44,29);
        RectFill(ink,42,22,16,26); Stroke(ochre,2,50,24,50,48);
        RectFill(red,18,18,64,5);
        Tri(indigo,11,55,51,79,89,55);
        Curve(indigo,8,12,62,48,46,88,62);
        Curve(jade,3,13,56,48,40,87,56);
        Stroke(ink,2,80,57,80,45);
        Oval(red,80,40,7,9); Stroke(red,3,80,32,80,26);
        Leaf(20,23,11,42); Leaf(20,22,34,35);
    }

    void Craftsman()
    {
        Stroke(ink,7,27,23,71,69); Stroke(red,4,27,23,68,66);
        Quad(ink,51,57,68,78,80,71,57,49);
        Quad(jade,54,57,69,75,76,71,57,54);
        Stroke(ink,9,30,71,74,24); Stroke(ochre,5,30,71,74,24);
        Tri(ink,17,80,29,62,38,73); Stroke(red,5,26,63,36,73);
        Glint(red,51,75,12);
        for (int i=0;i<3;i++)
        {
            Leaf(41-11*i,16+8*i,27-7*i,22+14*i);
            Leaf(59+11*i,16+8*i,73+7*i,22+14*i);
        }
    }

    void Silk()
    {
        for (int i=0;i<9;i++)
        {
            float y = 14+i*3, x = 18+i%3*3, u=73+i%3*3;
            Stroke(i%3==0?wood:ochre,4,x,y,u,y+44);
            Stroke(gold,1.2f,x,y+1,u,y+45);
        }
        Stroke(ink,10,39,62,60,35);
        Stroke(red,7,39,62,60,35);
        Curve(red,3,48,49,34,78,31,64);
        Curve(red,3,31,64,27,55,48,49);
        Curve(red,3,48,49,42,33,47,18);
        Glint(jade,21,59,8);
    }

    void Blade()
    {
        RectFill(wood,35,18,29,60); RectFill(ink,39,22,21,52);
        RectFill(jade,44,27,11,42);
        Stroke(ochre,7,29,79,70,79);
        Stroke(ochre,7,28,18,71,18);
        Quad(wood,14,40,14,57,45,55,45,42);
        RectFill(gold,14,44,33,9);
        Stroke(ochre,6,48,49,86,49);
        Stroke(paper,2,47,50,86,50);
        Curve(red,2.5f,57,53,69,71,78,64);
        Curve(red,2.5f,78,64,84,57,71,57);
    }

    void Eye()
    {
        // Paper with light concentrated in one thin corner.
        Quad(wood,20,25,15,67,74,77,82,34);
        Quad(gold,22,28,18,65,72,74,79,36);
        Tri(paper,44,69,72,74,76,50);
        Oval(ink,49,50,23,14);
        Tri(ink,17,49,39,62,39,38); Tri(ink,81,49,59,62,59,38);
        Oval(paper,49,50,20,11);
        Oval(jade,49,50,11,11); Oval(ink,49,50,6,7); Oval(paper,45,54,3,3);
        Glint(red,74,73,11);
        Stroke(red,3,48,30,48,21); Stroke(red,3,60,31,65,24);
    }

    void Needle()
    {
        RectFill(ochre,15,23,69,30);
        for (int i=0;i<11;i++) Stroke(wood,1.5f,18+i*6,23,18+i*6,53);
        Stroke(paper,3,16,43,40,43); Stroke(paper,3,63,43,84,43);
        Curve(red,3,39,43,49,16,63,43);
        Tri(ink,32,34,67,79,74,73);
        Oval(indigo,71,76,5,5); Oval(paper,71,76,2.5f,2.5f);
        Curve(red,3,71,76,16,86,24,64);
        Curve(red,3,24,64,27,57,45,61);
        Glint(gold,45,63,7);
    }

    void Toolkit()
    {
        Stroke(ink,8,42,33,29,73);
        Stroke(wood,5,42,33,29,73);
        Stroke(indigo,13,15,67,43,76);
        Stroke(ink,8,53,35,53,81); Stroke(ochre,4,53,44,53,81);
        Quad(indigo,58,36,69,71,82,79,70,38);
        Stroke(jade,4,70,68,62,43);
        Quad(ink,23,18,17,48,83,48,77,18);
        Quad(wood,26,21,21,45,79,45,74,21);
        RectFill(ochre,18,39,64,6); RectFill(red,45,29,10,16);
        Oval(gold,50,35,3,3);
    }

    void Purse()
    {
        Oval(ochre,65,66,17,17); Oval(paper,72,70,16,16);
        Glint(wood,42,77,6); Glint(ochre,79,50,5);
        Oval(indigo,44,33,27,16); Oval(jade,43,35,23,15);
        Quad(jade,24,41,30,54,53,54,66,39);
        Quad(indigo,31,51,23,66,57,64,51,51);
        Quad(jade,33,54,29,63,52,61,49,54);
        Stroke(red,5,28,51,55,51);
        Curve(red,3,49,51,67,53,77,31);
        Stroke(ochre,4,76,33,81,23);
        Curve(ink,2,28,29,41,22,59,37);
    }
}
