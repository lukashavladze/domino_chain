using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Geometry is planned before any GameObjects are built. All distances are board-local.
internal sealed class CampaignLayout
{

    // Tested at 0.285–0.315 unit intervals with the campaign tile.
    // The first hit has less momentum than a hit after a straight approach.
    const float FirstTurnLimit = 22f;
    const float RunningTurnLimit = 36f;
    public const int MinimumShapes = 4;
    public enum Shape { Switchback, Wave, Chevron, Arch, Swerve, Spiral, Circle, Horseshoe, Box, Elbows, Straight }
    readonly List<Shape> shapes = new();
    readonly List<int> groups = new();
    public sealed class Usage
    {
        public readonly Shape Dominant;
        readonly Dictionary<Shape,float> shares;
        public float Share(Shape shape) => shares.TryGetValue(shape,out float value)?value:0;
        public Usage(Dictionary<Shape,float> values)
        {
            shares=values;
            Dominant=values.OrderByDescending(pair=>pair.Value).First().Key;
        }
    }
    public Usage Summary { get; private set; }
    public int ShapeCount => shapes.Count;
    readonly System.Random random;
    readonly float spacing;
    readonly List<List<Vector2>> runs = new();
    public readonly List<List<Vector2>> Chains = new();
    public readonly int Starters, Blocked;
    public readonly string Theme;

    public float Coverage { get; private set; }
    public bool IsStraight(int chain) => shapes[groups[chain]]==Shape.Straight;

    public CampaignLayout(int level, int seed, int campaignLength, int attempt,
        Vector2 size, float spacing, float cell, int radius, Queue<Usage> recent = null)
    {
        this.spacing = spacing;
        random = new System.Random(unchecked(seed + level * 7919 + attempt * 104729));
        Starters = level <= 6 ? 4 : level <= 14 ? 3 : 2;
        // Add one or two required unlocks per board, then ease towards the physical capacity.
        float late = Mathf.Sqrt(Mathf.InverseLerp(26, Mathf.Max(27, campaignLength), level));
        Blocked = level <= 3 ? level + 1 : level <= 20
            ? 4 + Mathf.RoundToInt((level - 3) * 1.5f)
            : level <= 26 ? level + 10 : 36 + Mathf.RoundToInt(26 * late);

        if(Starters==2)
        {
            if(!BuildJunctions(size)) return;
            Theme=string.Join(" + ",shapes);
        }
        else
        {
        // Vary the partitions as well as the paths. Each band has one free
        // anchor; additional groups can depend on a neighbour across a seam.
        int maximum=Mathf.Min(7,Starters+Blocked);
        int count=new System.Random(unchecked(seed+level*971+attempt/32*7919)).Next(MinimumShapes,maximum+1);
        bool vertical=random.Next(2)==0 && (count<=6 || Starters>=3);
        float width=vertical?size.y:size.x, height=vertical?size.x:size.y;
        int bands=Starters>=3 && (count==7 || (vertical && random.Next(2)==0)) ? 3 : 2;
        int[] parts=Enumerable.Repeat(1,bands).ToArray();
        for(int i=bands;i<count;i++)
        {
            int k=Enumerable.Range(0,bands).OrderBy(j=>parts[j]+random.NextDouble()*1.35).First();
            parts[k]++;
        }
        var weights=parts.Select(n=>Mathf.Pow(n,.65f)*(.87f+.26f*(float)random.NextDouble())).ToArray();
        // Give a true straight chain a single lane, separate from folded switchbacks.
        int straightRow=-1;
        if(count<maximum && random.Next(recent!=null && recent.Count>0 &&
            recent.Last().Share(Shape.Straight)>0 ? 5 : 2)==0)
        {
            straightRow=random.Next(bands);
            count++;
        }
        int links=count-Starters;
        float bottom=-height/2;
        // Face neighbouring bands the same way so the edge paths can
        // physically reach across the seam at different points.
        bool parallel=Starters==2 && attempt%4!=3;
        for(int row=0;row<bands;row++)
        {
            float h=height*weights[row]/weights.Sum();
            int n=parts[row];
            float sign=random.Next(2)==0?1:-1;
            if(parallel) sign=(seed+attempt)%2==0 ? 1 : -1;
            float left=-width/2;
            if(row==straightRow)
            {
                float x=sign*(left+.55f);
                var start=new Vector2(x,bottom+.5f);
                var end=new Vector2(x,bottom+h-.5f);
                AddRun(random.Next(2)==0 ? new List<Vector2>{start,end} : new List<Vector2>{end,start});
                shapes.Add(Shape.Straight);
                left+=1.1f;
            }
            for(int col=0;col<n;col++)
            {
                float w=(width/2-left)/(n-col);
                if(col<n-1) w*=.8f+.4f*(float)random.NextDouble();
                if(col==0 && n>1 && h>=5.7f && width-h>4.9f*(n-1) && random.Next(3)==0)
                    w=h;
                if(Mathf.Min(w,h)<4.1f || w*h>width*height*.35f) return;
                bool link=(col>0 || row==straightRow) && links>0;
                if(link) links--;
                float small=Mathf.Min(w,h), large=Mathf.Max(w,h);
                var options=System.Enum.GetValues(typeof(Shape)).Cast<Shape>().Where(s=>!shapes.Contains(s) &&
                    ((int)s<=(int)Shape.Swerve || (!link && (s==Shape.Horseshoe ||

                    (s==Shape.Elbows && small>=5.8f && large-small<2.2f) ||
                    ((s==Shape.Circle || s==Shape.Spiral) && small>=5.7f && large/small<1.21f))) || (s==Shape.Box && small>=5.3f))).ToList();
                // Avoid filling a board with variants of the same serpentine path.
                if(shapes.Count(s=>(int)s<=(int)Shape.Swerve)>=Mathf.Max(2,count-3))
                    options.RemoveAll(s=>(int)s<=(int)Shape.Swerve);
                if(options.Count==0) return;
                // Prefer underused shapes, including the less common compact motifs.
                float Score(Shape s)
                {
                    float penalty=recent==null?0:recent.Sum(u=>u.Share(s)>0 ? .15f+.65f*u.Share(s) : 0);
                    if(recent!=null && recent.Count>0 && recent.Last().Share(s)>0) penalty+=.42f;
                    float bonus=s==Shape.Circle || s==Shape.Spiral ? .85f :
                        s==Shape.Elbows ? .5f :
                        s==Shape.Box || s==Shape.Horseshoe ? .14f : 0;
                    return (float)random.NextDouble()+bonus-penalty;
                }
                Shape style=options.OrderByDescending(Score).First();
                bool rotate=h>w;
                if(style==Shape.Circle || style==Shape.Spiral)
                {
                    RoundPath(small,style==Shape.Circle);
                    for(int p=0;p<runs.Last().Count;p++)
                        runs.Last()[p]=Vector2.Scale(runs.Last()[p],new Vector2(large/small,1));
                }
                else if(style==Shape.Elbows) Elbows(large,small);

                else if(style==Shape.Horseshoe)
                {
                    Horseshoe(small,large);
                    rotate=!rotate;
                }
                else if(style==Shape.Box)
                {
                    if(link) { BoxCoil(w,h); rotate=false; runs.Last().Reverse(); }
                    else BoxCoil(large,small);
                }
                else
                {
                    rotate=!link && (h>w*1.25f || (h>w*.78f && random.Next(2)==0));
                    float length=rotate?h:w, breadth=rotate?w:h;
                    int lanes=Mathf.RoundToInt(breadth/1.1f);
                    if(lanes<4 || (length<5.9f && style==Shape.Wave)) return;
                    Fold(new Rect(-length/2,-breadth/2,length,breadth),lanes,style);
                }
                var run=runs.Last();
                float flip=random.Next(2)==0?1:-1;
                if(parallel)
                    flip=(row==0?1:-1)*Mathf.Sign(rotate?run.Last().x:run.Last().y);
                float facing=link ? (run.Last().x>0?-1:1) : random.Next(2)==0?1:-1;
                if(parallel && !link && (int)style<=(int)Shape.Swerve && !rotate)
                    facing=run.Last().x>0?-1:1;
                for(int i=0;i<run.Count;i++)
                {
                    var p=run[i];
                    if(rotate) p=new Vector2(p.y,p.x);
                    float y=bottom+h/2+flip*p.y;
                    if(parallel) y+=(row==0?1:-1)*.085f;
                    run[i]=new Vector2(sign*(left+w/2+facing*p.x),y);
                }
                if(link && !ExtendToBlocker(run,runs[runs.Count-2],-sign)) return;
                shapes.Add(style);
                left+=w;
            }
            bottom+=h;
        }
        if(vertical)
            foreach(var run in runs)
                for(int i=0;i<run.Count;i++) run[i]=new Vector2(run[i].y,run[i].x);
        Theme=string.Join(" + ",shapes);
        if(ShapeCount!=count || links!=0) return;

        if (!SplitRuns()) return;
        }
        foreach (var chain in Chains)
        {
            for (int i = 1; i < chain.Count - 1; i++)
            {
                var incoming = chain[i] - chain[i-1];
                var outgoing = chain[i+1] - chain[i];
                if (incoming.magnitude < .285f || incoming.magnitude > .315f ||
                    outgoing.magnitude < .285f || outgoing.magnitude > .315f) return;
                float limit = i == 1 ? FirstTurnLimit : RunningTurnLimit;
                if (Vector2.Angle(incoming, outgoing) > limit) return;
            }
        }
        if (!CheckCoverage(size,cell,radius)) return;
        if(recent!=null && recent.Count>0 && recent.Last().Dominant==Summary.Dominant) Coverage=0;
        if(recent==null && (((int)Summary.Dominant ^ level ^ seed)&1)!=0) Coverage=0;
    }

    public bool CheckCoverage(Vector2 size,float cell,int radius)
    {
        int count=shapes.Count;
        int columns = Mathf.CeilToInt(size.x / cell);
        int rowsTotal = Mathf.CeilToInt(size.y / cell);
        // Attribute edge cells to every group that reaches them, so overlaps
        // cannot disguise a large footprint. Count total coverage only once.
        var covered=new int[columns,rowsTotal];
        int filled=0, total=0;
        var cells=new int[count];
        var tiles=new int[count];
        for(int i=0;i<Chains.Count;i++)
        foreach(var point in Chains[i])
        {
            int group=groups[i], bit=1<<group;
            tiles[group]++;
            total++;
            int x=Mathf.FloorToInt((point.x+size.x/2)/cell);
            int y=Mathf.FloorToInt((point.y+size.y/2)/cell);
            for(int a=Mathf.Max(0,x-radius);a<=Mathf.Min(columns-1,x+radius);a++)
            for(int b=Mathf.Max(0,y-radius);b<=Mathf.Min(rowsTotal-1,y+radius);b++)
            {
                if ((covered[a,b]&bit)!=0) continue;
                if(covered[a,b]==0) filled++;
                covered[a,b]|=bit;
                cells[group]++;
            }
        }
        var shares=new Dictionary<Shape,float>();
        for(int i=0;i<count;i++)
        {
            float share=(float)cells[i]/(columns*rowsTotal);
            if(share>.35f || tiles[i]>.35f*total) return false;
            shares.Add(shapes[i],share);
        }
        // Similar switchbacks share one visual budget even when rotated.
        int similarCells=0, similarTiles=0;
        for(int i=0;i<count;i++)
            if(shapes[i]==Shape.Horseshoe || shapes[i]==Shape.Swerve || shapes[i]==Shape.Switchback)
            {
                similarCells+=cells[i];
                similarTiles+=tiles[i];
            }
        if(similarCells>.35f*columns*rowsTotal || similarTiles>.35f*total) return false;
        Summary=new Usage(shares);
        Coverage=(float)filled/(columns*rowsTotal);
        return Coverage>=.9f;
    }

    // Nested right angles. Alternate which edge joins the next L.
    void Elbows(float width,float height)
    {
        var path=new List<Vector2>();
        const float pitch=1.12f, r=pitch/2;
        float top=height/2-1.04f, right=width/2-1.04f;
        int lanes=1+Mathf.FloorToInt((height-2.4f)/pitch);
        for(int i=0;i<lanes;i++)
        {
            float x=-width/2+.5f+i*pitch, y=-height/2+.5f+i*pitch;
            bool down=i%2==0;
            if(i==0) path.Add(new Vector2(x,top));
            for(int j=0;j<=24;j++)
            {
                float a=(down?j:24-j)*Mathf.PI/48;
                path.Add(new Vector2(x+r-r*Mathf.Cos(a),y+r-r*Mathf.Sin(a)));
            }
            path.Add(down?new Vector2(right,y):new Vector2(x,top));
            if(i+1==lanes) break;
            for(int j=1;j<=48;j++)
            {
                float a=j*Mathf.PI/48;
                float along=r*Mathf.Sin(a), across=r*(1-Mathf.Cos(a));
                path.Add(down?new Vector2(right+along,y+across):new Vector2(x+across,top+along));
            }
        }
        AddRun(path);
    }

    void BoxCoil(float length,float breadth)
    {
        float x=length/2-.52f, y=breadth/2-.52f;
        float pitch=breadth/Mathf.RoundToInt(breadth/1.14f);
        var corners=new List<Vector2>{new(-x,-y)};
        float left=-x,bottom=-y;
        while(x-left>1.1f && y-bottom>1.1f)
        {
            corners.Add(new Vector2(x,bottom));
            corners.Add(new Vector2(x,y));
            corners.Add(new Vector2(left,y));
            bottom+=pitch;
            if(y-bottom<.6f) break;
            corners.Add(new Vector2(left,bottom));
            x-=pitch; y-=pitch; left+=pitch;
        }
        var path=new List<Vector2>{corners[0]};
        for(int i=1;i<corners.Count-1;i++)
        {
            var u=(corners[i]-corners[i-1]).normalized;
            var v=(corners[i+1]-corners[i]).normalized;
            for(int k=0;k<=24;k++)
            {
                float t=k*Mathf.PI/48;
                path.Add(corners[i]+.55f*((Mathf.Sin(t)-1)*u+(1-Mathf.Cos(t))*v));
            }
        }
        path.Add(corners.Last());
        AddRun(path);
    }

    // Let the existing fall sweep verify a physical dependency across regions.
    bool ExtendToBlocker(List<Vector2> run,List<Vector2> target,float sign)
    {
        var end=run.Last();
        float distance=float.PositiveInfinity;
        foreach(var point in target)
            if (Mathf.Abs(point.y-end.y)<.32f)
                distance=Mathf.Min(distance,(point.x-end.x)*sign);
        if(distance>3.4f || distance<.55f) return false;
        int extra=Mathf.RoundToInt((distance-.68f)/spacing);
        for(int i=1;i<=extra;i++) run.Add(end+Vector2.right*(sign*i*spacing));
        return true;
    }

    void Fold(Rect area, int lanes, Shape style)
    {
        var path = new List<Vector2>();
        float step=area.height/lanes;
        float radius=step/2;
        float half=area.width/2-.55f-radius;
        // Leave room between adjacent lanes even on the narrowest partitions.
        float amplitude=Mathf.Min(1.05f,half*.28f,(step-.68f)/Mathf.Sin(Mathf.PI/(lanes-1)));
        for(int i=0;i<lanes;i++)
        {
            float y=area.yMin+(i+.5f)*step;
            int sign=i%2==0?1:-1;
            for(int j=0;j<=120;j++)
            {
                float t=sign>0?j/120f:1-j/120f;
                float bend=style switch {
                    Shape.Wave => Mathf.Cos(2*Mathf.PI*t),
                    Shape.Swerve => Mathf.Cos(Mathf.PI*t),
                    Shape.Chevron => 1-2*Mathf.Sqrt(4*(t-.5f)*(t-.5f)+.009f),
                    Shape.Arch => Mathf.Sin(Mathf.PI*t),
                    _ => 0
                };
                float taper=Mathf.Sin(Mathf.PI*i/(lanes-1));
                float edge=Mathf.Min(t,1-t)*2*half;
                float offset=amplitude*bend*taper*Mathf.SmoothStep(0,1,edge/1.65f);
                path.Add(new Vector2((2*t-1)*half,y+offset));
            }

            if (i == lanes - 1) continue;
            for (int j = 1; j < 24; j++)
            {
                float angle = j * Mathf.PI / 24;
                path.Add(new Vector2(sign * (half + radius * Mathf.Sin(angle)),
                    y + radius * (1 - Mathf.Cos(angle))));
            }
        }
        AddRun(path);
    }

    // Wind out from a circular core. Only the outer turns square off to reach the corners.
    void RoundPath(float side, bool rings)
    {
        float outer=side*.5f-.48f;
        int turns=Mathf.Max(2,Mathf.RoundToInt((outer-.94f)/.92f));
        float inner=.94f;
        float start=random.Next(4)*Mathf.PI*.5f;
        var path=new List<Vector2>();
        // Lead in with a constant-radius arc before the first outward transition.
        for(int i=rings ? -136 : 0;i<=turns*240;i++)
        {
            float t=i/240f;
            float angle=start+2*Mathf.PI*t;
            float progress=rings ? Mathf.Max(0,Mathf.Floor(t)+Mathf.SmoothStep(0,1,(t%1)/.42f)) : t;
            // Ease the final revolution outward without shrinking the gap at the seam.
            if (!rings && t>turns-1) progress+=.21f*Mathf.Sin(Mathf.PI*(t-turns+1));
            float radius=Mathf.Lerp(inner,outer,progress/turns);
            float power=2+(rings?2.2f:4f)*Mathf.SmoothStep(0,1,(radius/outer-.59f)/.41f);
            float x=Mathf.Cos(angle), y=Mathf.Sin(angle);
            float norm=Mathf.Pow(Mathf.Pow(Mathf.Abs(x),power)+Mathf.Pow(Mathf.Abs(y),power),1/power);
            path.Add(new Vector2(x,y)*(radius/norm));
        }
        path.Reverse();
        AddRun(path);
    }

    // Nested open U paths. Each pair of legs connects to the next pair at the base.
    void Horseshoe(float span,float height)
    {
        int pairs=Mathf.Max(2,Mathf.RoundToInt(span/2.15f));
        float step=span/(2*pairs);
        float bottom=-height/2+.52f+step/2;
        float top=height/2-.53f;
        var path=new List<Vector2>();
        for(int i=0;i<pairs;i++)
        {
            float sign=i%2==0?1:-1;
            float x=(pairs-i-.5f)*step;
            float r=Mathf.Min(x,1.65f);
            float y=top-i*step-r;
            path.Add(new Vector2(-sign*x,bottom));
            for(int side=-1;side<=1;side+=2)
            for(int j=0;j<=32;j++)
            {
                float a=(j/32f+(side<0?0:1))*Mathf.PI/2;
                path.Add(new Vector2(sign*(side*(x-r)-r*Mathf.Cos(a)),y+r*Mathf.Sin(a)));
            }
            path.Add(new Vector2(sign*x,bottom));
            if(i==pairs-1) break;
            for(int j=1;j<40;j++)
            {
                float a=j*Mathf.PI/40;
                path.Add(new Vector2(sign*(x-step*.5f*(1-Mathf.Cos(a))),bottom-step*.5f*Mathf.Sin(a)));
            }
        }
        AddRun(path);
    }

    void AddRun(List<Vector2> path)
    {
        var samples = new List<Vector2> { path[0] };
        float next = spacing;
        for (int i = 1; i < path.Count; i++)
        {
            Vector2 delta = path[i] - path[i-1];
            float length = delta.magnitude;
            while (next <= length)
            {
                samples.Add(path[i-1] + delta.normalized * next);
                next += spacing;
            }
            next -= length;
        }
        runs.Add(samples);
    }

    // Each strip faces a previously built transverse path. A bundle of three
    // parallel tracks presents three separate side faces to the incoming line.
    bool BuildJunctions(Vector2 size)
    {
        int total=Starters+Blocked;
        int inner=Mathf.Clamp(total/5,4,13);
        int layers=Mathf.Max(12,Mathf.CeilToInt(Blocked*.5f)+1-inner+random.Next(2));
        int[] widths=Enumerable.Repeat(1,layers).ToArray();
        widths[0]=Starters;
        int extra=total-inner-widths.Sum();
        if(extra<2) return false;
        var order=Enumerable.Range(1,layers-2).OrderBy(i=>random.Next()).ToArray();
        int triples=Mathf.Min(extra/3,Mathf.Max(1,total/19));
        for(int j=0;j<triples;j++) { widths[order[j]]=3; extra-=2; }
        foreach(int j in order)
        {
            if(extra<=Mathf.Max(1,layers-6)) break;
            if(widths[j]==1) { widths[j]=2; extra--; }
        }
        var bounds=new Rect(-size.x/2,-size.y/2,size.x,size.y);
        // Reserve enough space for a centre motif even on the largest campaigns.
        float density=Mathf.InverseLerp(45,64,total);
        var inset=new float[4];
        var bundle=new int[4];
        int edge=random.Next(4);
        var designs=new[]{ Shape.Arch,Shape.Swerve,Shape.Chevron,Shape.Wave,Shape.Straight }
            .OrderBy(s=>random.Next()).ToArray();
        for(int k=0;k<layers;k++)
        {
            int previous=edge;
            if(k>0) edge=(edge+(random.Next(2)==0?1:3))%4;
            bool horizontal=edge%2==0;
            int near=horizontal?3:0, far=horizontal?1:2;
            if(previous==far || (k==0 && random.Next(2)==0)) (near,far)=(far,near);
            float length=horizontal?bounds.width:bounds.height;
            int lanes=widths[k];
            float pitch=lanes==3?.44f:.57f;
            float fromEdge=k==0?.50f:.54f-.055f*density;
            float thickness=fromEdge+(lanes-1)*pitch+(lanes==3?.17f:lanes==2?.37f:.44f);
            if(lanes==1) thickness+=.10f;
            if(lanes!=3) thickness-=.205f*density;
            float stop=k==0?.24f:(bundle[near]==3?.293f:bundle[near]==2?.51f:.68f)-inset[near];
            if(stop<.04f) return false;
            float end=length-(bundle[far]>0?.15f:.24f);
            var direction=horizontal?Vector2.right:Vector2.up;
            if(near==1 || near==2) direction=-direction;
            var normal=edge==0?Vector2.up:edge==1?Vector2.left:edge==2?Vector2.down:Vector2.right;
            var origin=bounds.center-direction*length/2-normal*(horizontal?bounds.height:bounds.width)/2;
            var style=designs[k%designs.Length];
            if(!shapes.Contains(style)) shapes.Add(style);
            int group=shapes.IndexOf(style);
            bool split=extra>0 && k>1 && bundle[far]>0 && lanes!=3 && length>6;
            float cut=length*(.39f+.22f*(float)random.NextDouble());
            float phase=random.Next(2)==0 ? 1 : -1;
            for(int lane=0;lane<lanes;lane++)
            {
                var anchor=origin+normal*(fromEdge+lane*pitch);
                void Track(float exit,float head)
                {
                    int steps=Mathf.CeilToInt(Mathf.Abs(head-exit)/spacing);
                    var path=new List<Vector2>();
                    for(int j=0;j<=steps;j++)
                    {
                        float u=Mathf.Lerp(exit,head,(float)j/steps);
                        float t=u/length;
                        float bend=style switch {
                            Shape.Arch=>Mathf.Sin(t*Mathf.PI),
                            Shape.Wave=>Mathf.Sin(t*2*Mathf.PI),
                            Shape.Chevron=>1-2*Mathf.Abs(2*t-1),
                            Shape.Swerve=>Mathf.Cos(t*Mathf.PI),
                            _=>0
                        };
                        float taper=Mathf.SmoothStep(0,1,(Mathf.Min(u,length-u)-1.3f)/1.7f);
                        path.Add(anchor+direction*u+normal*(phase*bend*taper*(lanes==3?.008f:lanes==2?.13f-.065f*density:.27f-.135f*density)));
                    }
                    // Fit both ends of the track. An accumulated partial step at
                    // the outer edge would put a starter directly at the junction.
                    float arc=0;
                    for(int j=1;j<path.Count;j++) arc+=Vector2.Distance(path[j-1],path[j]);
                    int intervals=Mathf.Max(1,Mathf.RoundToInt(arc/spacing));
                    float pitchAlong=Mathf.Clamp(arc/intervals,.29f,.313f);
                    var sampled=new List<Vector2>{path[0]};
                    float remaining=pitchAlong;
                    for(int j=1;j<path.Count;j++)
                    {
                        var v=path[j]-path[j-1];
                        float len=v.magnitude;
                        while(remaining<=len+.00001f)
                        {
                            sampled.Add(path[j-1]+remaining*v.normalized);
                            remaining+=pitchAlong;
                        }
                        remaining-=len;
                    }
                    sampled.Reverse();
                    Chains.Add(sampled);
                    groups.Add(group);

                }
                if(split && (lane==0 || (extra>0 && random.Next(2)==0)))
                {
                    Track(stop,cut-.28f);
                    Track(length-((bundle[far]==3?.293f:bundle[far]==2?.51f:.74f)-inset[far]),cut+.28f);
                    extra--;
                }
                else Track(stop,end);
            }
            if(edge==0) bounds.yMin+=thickness;
            if(edge==1) bounds.xMax-=thickness;
            if(edge==2) bounds.yMax-=thickness;
            if(edge==3) bounds.xMin+=thickness;
            inset[edge]=thickness-fromEdge-(lanes-1)*pitch;
            bundle[edge]=lanes;
        }
        if(extra!=0 || Mathf.Min(bounds.width,bounds.height)<4) return false;

        // Finish the open centre with one continuous motif feeding the last strip.
        bool swap=edge%2==0;
        float w=swap?bounds.height:bounds.width, h=swap?bounds.width:bounds.height;
        int rows=Mathf.RoundToInt(h/1.09f);
        int motif=random.Next(4);
        if(motif==0 || motif==1)
        {
            shapes.Add(motif==0 ? Shape.Horseshoe : Shape.Elbows);
            if(motif==0) Horseshoe(h,w); else Elbows(h,w);
            var path=runs.Last();
            path.Reverse();
            for(int j=0;j<path.Count;j++) path[j]=new Vector2(path[j].y,path[j].x);
            var step=(path.Last()-path[path.Count-2]).normalized*spacing;
            path.Add(path.Last()+step);
            path.Add(path.Last()+step);
        }
        else if(motif==2)
        {
            shapes.Add(Shape.Switchback);
            Fold(new Rect(-w/2,-h/2,w,h),rows,Shape.Switchback);
        }
        else
        {
            shapes.Add(Shape.Box);
            BoxCoil(w,h);
            runs[0].Reverse();
        }
        var core=runs[0];
        float facing=(edge==1 || edge==2)?1:-1;
        float sign=Mathf.Sign(core.Last().x)*facing;
        float flip=random.Next(2)==0?1:-1;
        for(int i=0;i<core.Count;i++)
        {
            var p=new Vector2(core[i].x*sign,core[i].y*flip);
            core[i]=bounds.center+(swap?new Vector2(p.y,p.x):p);
        }
        if(core.Count<inner*9) return false;
        return SplitRuns();
    }

    bool SplitRuns()
    {
        // Cut at a reachable distance, so a dependency exists only if the physical sweep agrees.
        int[] parts = Enumerable.Repeat(1, runs.Count).ToArray();
        for (int i = Chains.Count + runs.Count; i < Blocked + Starters; i++)
        {
            int best = -1;
            double highest = 0;
            for (int j = 0; j < runs.Count; j++)
            {
                if (shapes[shapes.Count-runs.Count+j]==Shape.Straight || runs[j].Count < (parts[j]+1)*9) continue;
                double score = runs[j].Count * (.75 + random.NextDouble()*.5) / parts[j];
                if (score <= highest) continue;
                highest = score;
                best = j;
            }
            if (best < 0) return false;
            parts[best]++;
        }
        for (int i=0; i<runs.Count; i++)
        {
            var run = runs[i];
            int start = 0;
            for (int j=1; j<=parts[i]; j++)
            {
                int end = run.Count;
                if (j < parts[i])
                {
                    int jitter = Mathf.Min(4, run.Count / parts[i] / 5);
                    int ideal = j * run.Count / parts[i] + random.Next(-jitter, jitter+1);
                    int last = run.Count - (parts[i]-j)*7;
                    float best = float.NegativeInfinity;
                    // Keep the break off a tight bend: the last tile falls along its incoming tangent.
                    for (int k = Mathf.Max(start+6,ideal-6); k <= Mathf.Min(last,ideal+6); k++)
                    {
                        // The following chain begins at k+1.
                        if (Vector2.Angle(run[k+2]-run[k+1],run[k+3]-run[k+2]) > FirstTurnLimit)
                            continue;
                        float reach = Vector2.Dot((run[k-1]-run[k-2]).normalized,
                            (run[k+1]-run[k-1]).normalized);
                        float score = reach - .003f*Mathf.Abs(k-ideal);
                        if (score <= best) continue;
                        best = score;
                        end = k;
                    }
                    if (end == run.Count) return false;
                }
                if (end - start < 6) return false;
                Chains.Add(run.GetRange(start, end-start));
                groups.Add(shapes.Count-runs.Count+i);
                start = end+1;
            }
        }
        return Chains.Count == Blocked + Starters;
    }
}

