using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using Footprint = DominoBlockingCalculator.Footprint;

// Geometry is planned before any GameObjects are built. All distances are board-local.
internal sealed class CampaignLayout
{

    // Tested at 0.285–0.315 unit intervals with the campaign tile.
    // The first hit has less momentum than a hit after a straight approach.
    const float FirstTurnLimit = 22f;
    const float RunningTurnLimit = 36f;
    public const int MinimumShapes = 5;
    public const float MinimumCoverage = .90f;
    public enum Shape { Switchback, Wave, Chevron, Arch, Swerve, Spiral, Circle, Horseshoe, Box, Elbows, Straight, Curl, DoubleArch, Ripple, Shoulder, Zigzag, Dip, HalfCircle, Oval }
    int hybrids;
    float seamVariation;
    readonly List<Shape> shapes = new();
    readonly List<int> groups = new();
    public sealed class Usage
    {
        public readonly Shape Dominant;
        readonly Dictionary<Shape,float> shares;
        public float Share(Shape shape) => shares.TryGetValue(shape,out float value)?value:0;
        const int Side=8;
        readonly Shape?[] map=new Shape?[Side*Side];
        float clusters, parallel, sizeSpread, composition;
        Vector3 blocking;
        bool hasBlocking;

        // Distribution of forks and joins by unlock depth, independent of line order.
        float difficultyCost,themeCost;
        readonly float[] routes=new float[8*16];
        public void RecordRoutes<T>(Dictionary<T,int> depths,Dictionary<T,int> incoming,Dictionary<T,int> outgoing)
        {
            System.Array.Clear(routes,0,routes.Length);
            foreach(var node in depths)
            {
                outgoing.TryGetValue(node.Key,out int exits);
                int index=16*Mathf.Min(7,node.Value-1)+4*Mathf.Min(3,incoming[node.Key])+Mathf.Min(3,exits);
                routes[index]+=1f/depths.Count;
            }
        }

        float RouteOverlap(Usage old)
        {
            float shared=0;
            for(int i=0;i<routes.Length;i++) shared+=Mathf.Min(routes[i],old.routes[i]);
            return shared;
        }

        public void RecordBlocking(int lines,int multiple,int longest,int forks)
        {
            blocking=new Vector3((float)multiple/lines,longest/5f,(float)forks/lines);
            hasBlocking=true;
        }

        public void RecordLayout(CampaignLayout layout,Vector2 size)
        {
            // Sample in normalized board space so quarter turns also compare on rectangular boards.
            float mean=layout.AverageLength;
            sizeSpread=layout.Chains.Average(p=>Mathf.Abs(p.Count-mean))/mean*2;
            composition=.5f*Mathf.Min(1,layout.hybrids/3f)+.5f*Mathf.Min(1,layout.seamVariation/2f);
            // Rank by actual independent contacts. Early boards favor short solutions,
            // later ones favor deeper joins and fewer routes opening together.
            if(hasBlocking)
            {
                float depth=0, fanOut=0;
                for(int i=0;i<routes.Length;i++)
                {
                    depth+=routes[i]*(i/16);
                    if(i%4>=3) fanOut+=routes[i];
                }
                float easy=.19f*layout.Blocked+1.4f*depth+5*blocking.x;
                float hard=-1.5f*depth-9*blocking.x+5*fanOut+.48f*layout.Starters;
                difficultyCost=Mathf.Lerp(easy,hard,layout.pressure);
            }
            float target=layout.focus==layout.accent ? .24f : .145f;
            themeCost=18*(Mathf.Max(0,target-Share(layout.focus))+Mathf.Max(0,target-Share(layout.accent)));
            foreach(var curve in new[]{Shape.Circle,Shape.Spiral,Shape.HalfCircle})
                if(!layout.Featured(curve)) themeCost+=5*Mathf.Max(0,Share(curve)-.09f);
            var nearest=Enumerable.Repeat(float.MaxValue,map.Length).ToArray();
            var centers=new List<Vector2>();
            var families=new List<Shape>();
            var axes=new List<Vector2>();
            for(int i=0;i<layout.Chains.Count;i++)
            {
                var family=layout.shapes[layout.groups[i]];
                families.Add(family);
                var center=Vector2.zero;
                foreach(var p in layout.Chains[i])
                {
                    center+=p;
                    float x=(p.x/size.x+.5f)*Side, y=(p.y/size.y+.5f)*Side;
                    int col=Mathf.Clamp((int)x,0,Side-1), row=Mathf.Clamp((int)y,0,Side-1);
                    int index=row*Side+col;
                    float d=new Vector2(x-col-.5f,y-row-.5f).sqrMagnitude;
                    if(d>=nearest[index]) continue;
                    nearest[index]=d;
                    map[index]=family;
                }
                center/=layout.Chains[i].Count;
                var path=layout.Chains[i];
                var axis=(path.Last()-path[0]).normalized;
                for(int j=0;j<i;j++)
                {
                    var offset=center-centers[j];
                    if(Mathf.Abs(Vector2.Dot(axis,axes[j]))>.95f &&
                        Mathf.Abs(Vector2.Dot(offset,axis))<1.6f && offset.sqrMagnitude<6.25f)
                        parallel+=1f/layout.Chains.Count;
                }
                axes.Add(axis);
                centers.Add(center);
            }
            for(int i=0;i<centers.Count;i++)
            {
                int first=-1,second=-1;
                float near=float.MaxValue,next=float.MaxValue;
                for(int j=0;j<centers.Count;j++)
                {
                    if(i==j) continue;
                    float d=(centers[i]-centers[j]).sqrMagnitude;
                    if(d<near) { next=near; second=first; near=d; first=j; }
                    else if(d<next) { next=d; second=j; }
                }
                if(second>=0 && families[first]==families[i] && families[second]==families[i])
                    clusters+=1f/centers.Count;
            }
        }

        float Similarity(Usage other)
        {
            float best=0;
            for(int transform=0;transform<8;transform++)
            {
                int same=0,total=0;
                for(int i=0;i<map.Length;i++)
                {
                    int x=i%Side,y=i/Side;
                    if((transform&1)!=0) x=Side-1-x;
                    if((transform&2)!=0) y=Side-1-y;
                    var b=other.map[(transform&4)!=0 ? x*Side+y : y*Side+x];
                    if(!map[i].HasValue && !b.HasValue) continue;
                    total++;
                    if(map[i]==b) same++;
                }
                best=Mathf.Max(best,(float)same/Mathf.Max(1,total));
            }
            return best;
        }

        // Lower is preferred. No score disqualifies an otherwise playable board.
        public float Penalty(Queue<Usage> history)
        {
            float score=difficultyCost+3*parallel+5*clusters+6*Mathf.Max(0,Share(Dominant)-.27f)
                +8*Mathf.Max(0,Share(Shape.Straight)-.15f)
                +7*Mathf.Max(0,Share(Shape.Swerve)+Share(Shape.Horseshoe)+Share(Shape.Arch)-.25f)
                -.12f*(shares.Count-MinimumShapes);
            score+=themeCost;
            score-=.35f*Mathf.Clamp01(sizeSpread)+.45f*composition;
            if(history==null || history.Count==0) return score;
            float worst=0;
            int age=history.Count;
            foreach(var old in history)
            {
                float similarity=Similarity(old);
                worst=Mathf.Max(worst,similarity);
                if(age-- >5) continue;
                score+=.45f*similarity;
                if(old.Dominant==Dominant) score+=.18f;
                if(hasBlocking && old.hasBlocking)
                    score+=.25f*Mathf.Clamp01(1-Vector3.Distance(blocking,old.blocking)*4)
                        +2.6f*Mathf.Max(0,RouteOverlap(old)-.48f);
            }
            foreach(var shape in shares.Keys)
                if(!history.Any(old=>old.Share(shape)>0)) score-=.25f;
            return score+2*worst+14*Mathf.Max(0,worst-.52f);
        }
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
    public int Starters { get; private set; }
    public bool AcceptStarters(int count)
    {
        Starters=count;
        if(branching) return count==TargetStarts && Blocked>=MinimumBlocked;
        return Mathf.Abs(count-TargetStarts)<=1 && count<=Mathf.RoundToInt(Mathf.Lerp(10,5,challenge)) && Blocked>=MinimumBlocked;
    }
    public int Blocked => Chains.Count-Starters;
    public readonly int MinimumMulti, DepthLimit, LineLimit;
    public readonly int TargetStarts, MinimumBlocked, MinimumBranches;
    public float AverageLength { get; private set; }
    readonly bool branching;
    readonly float challenge,pressure;
    static readonly (Shape primary, Shape secondary, string name)[] Styles =
    {
        (Shape.Circle,Shape.Circle,"Open circles"),
        (Shape.Spiral,Shape.Spiral,"Spirals"),
        (Shape.Straight,Shape.Straight,"Straight runs"),
        (Shape.Swerve,Shape.Swerve,"S curves"),
        (Shape.Horseshoe,Shape.Horseshoe,"U turns"),
        (Shape.Circle,Shape.Spiral,"Circles and spirals"),
        (Shape.Elbows,Shape.Straight,"Corners and straights"),
        (Shape.HalfCircle,Shape.Swerve,"Half circles and S curves"),
        (Shape.Horseshoe,Shape.Elbows,"U turns and corners"),
        (Shape.Spiral,Shape.Straight,"Spirals and straights"),
        (Shape.Wave,Shape.Elbows,"Waves and corners"),
        (Shape.Circle,Shape.Horseshoe,"Circles and U turns")
    };
    readonly Shape focus,accent;
    bool Featured(Shape shape)=>shape==focus || shape==accent;

    static bool DiagonalRun(List<Vector2> points)
    {
        int run=0;
        Vector2 axis=Vector2.zero;
        for(int i=1;i<points.Count;i++)
        {
            var dir=(points[i]-points[i-1]).normalized;
            if(Mathf.Min(Mathf.Abs(dir.x),Mathf.Abs(dir.y))<.035f) { run=0; continue; }
            if(run==0 || Vector2.Dot(dir,axis)<.99985f) { axis=dir; run=1; }
            else if(++run>=4) return true;
        }
        return false;
    }
    const float ShapeLimit=.35f;
    public readonly string Theme;

    public float Coverage { get; private set; }
    public bool IsStraight(int chain) => shapes[groups[chain]]==Shape.Straight;

    public CampaignLayout(int level, int seed, int campaignLength, int attempt,
        Vector2 size, float spacing, float cell, int radius,
        DominoBlockingCalculator plannerPhysics=null, Vector3 tileSize=default)
    {
        this.spacing = spacing;
        random = new System.Random(unchecked(seed + level * 7919 + attempt * 104729));
        float progress=Mathf.InverseLerp(1,200,level);
        float late=Mathf.InverseLerp(200,Mathf.Max(201,campaignLength),level);
        challenge=.8f*progress+.2f*late;
        pressure=.55f*Mathf.InverseLerp(3,50,level)+.30f*progress+.15f*late;
        // Rotate each block by one so a theme never repeats within ten levels.
        int ordinal=level-1;
        var style=Styles[(ordinal+ordinal/Styles.Length)%Styles.Length];
        focus=style.primary;
        accent=style.secondary;
        TargetStarts=Mathf.RoundToInt(Mathf.Lerp(9,5,challenge));
        DepthLimit=Mathf.RoundToInt(Mathf.Lerp(5,8,Mathf.Min(1,challenge*1.25f)));
        LineLimit=Mathf.RoundToInt(Mathf.Lerp(58,38,Mathf.Min(1,challenge*1.15f)));
        MinimumBlocked=Mathf.RoundToInt(Mathf.Lerp(5,37,challenge));
        MinimumMulti=Mathf.RoundToInt(Mathf.Lerp(1,3.4f,challenge));
        MinimumBranches=Mathf.RoundToInt(Mathf.Lerp(1,3,challenge));
        const int branchStart=120;
        float density=Mathf.InverseLerp(branchStart,Mathf.Max(branchStart+1,campaignLength),level);
        bool shapeFirst=plannerPhysics!=null;
        branching=shapeFirst || level>=branchStart || attempt>=100;
        if(branching)
        {
            TargetStarts=Mathf.RoundToInt(Mathf.Lerp(7,3,density));
            MinimumBlocked=Mathf.RoundToInt(Mathf.Lerp(19,86,density*density));
            MinimumBlocked=Mathf.Max(MinimumBlocked,Mathf.RoundToInt(Mathf.Lerp(19,55,density)));
            DepthLimit=level<branchStart ? 6 : 8;
            if(level<branchStart)
            {
                TargetStarts=Mathf.RoundToInt(Mathf.Lerp(9,7,level/(float)branchStart));
                MinimumBlocked=Mathf.RoundToInt(Mathf.Lerp(6,19,level/(float)branchStart));
            }
            if(!shapeFirst && attempt%4==0)
            {
                if(level<=3) TargetStarts+=4-level;
                else if(level>=50) TargetStarts=Mathf.Max(3,TargetStarts-1);
            }
            if(shapeFirst)
            {
                // Ease the first few levels with more independent starting lines.
                // Keep the required blocked count and all physical constraints.
                if(level<=3) TargetStarts+=4-level;
                if(level>=50 && attempt%3!=0)
                    TargetStarts=Mathf.Max(3,TargetStarts-(level>=200 ? 2 : 1));
                if(!new ShapePlanner(this,size,cell,radius,plannerPhysics,tileSize).Build()) return;
            }
            else BuildBranches(size,density,attempt%4,attempt%8);
        }
        else if (!BuildJunctions(size)) return;
        var designs=shapes.ToArray();
        shapes.Clear();
        for(int i=0;i<Chains.Count;i++)
        {
            var family=VisualFamily(Chains[i],designs[groups[i]]);
            if(!shapes.Contains(family)) shapes.Add(family);
            groups[i]=shapes.IndexOf(family);
        }
        Theme = (shapeFirst ? "Shape-first · " : "Fallback · ")+style.name+" · "+string.Join(" + ", shapes);
        foreach (var chain in Chains)
        {
            if(DiagonalRun(chain) || chain.Count>LineLimit || chain.Count<(branching ? 7 : 10)) return;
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
        AverageLength=(float)Chains.Sum(path=>path.Count)/Chains.Count;
        float target=Mathf.Lerp(44,21,challenge);
        if((!branching && Mathf.Abs(AverageLength-target)>5) || !CheckCoverage(size,cell,radius)) return;

    }

    // Classify the actual section after splitting. Reflection and reversal preserve
    // the bend count, total turning angle and distance from the chord.
    static Shape VisualFamily(List<Vector2> path,Shape design)
    {
        var chord=path.Last()-path[0];
        var normal=new Vector2(-chord.y,chord.x).normalized;
        float peak=0,turn=0,run=0,largest=0;
        int bends=0;
        void FinishBend()
        {
            float magnitude=Mathf.Abs(run);
            if(magnitude>=28f) { bends++; largest=Mathf.Max(largest,magnitude); }
        }
        for(int i=1;i<path.Count-1;i++)
        {
            peak=Mathf.Max(peak,Mathf.Abs(Vector2.Dot(path[i]-path[0],normal)));
            float angle=Vector2.SignedAngle(path[i]-path[i-1],path[i+1]-path[i]);
            if(Mathf.Abs(angle)<1f) continue;
            if(angle*run<0) { FinishBend(); run=0; }
            run+=angle;
            turn+=Mathf.Abs(angle);
        }
        FinishBend();
        if(peak<.16f || peak<.025f*chord.magnitude || turn<28) return Shape.Straight;
        if(bends<=1)
        {
            if(design==Shape.HalfCircle && turn>=145) return Shape.HalfCircle;
            if(turn>245 && (design==Shape.Circle || design==Shape.Oval)) return design;
            if(turn>245) return design==Shape.Box ? Shape.Box : Shape.Spiral;
            if(turn>135) return Shape.Horseshoe;
            return turn>65 ? Shape.Elbows : Shape.Arch;
        }
        if(design==Shape.HalfCircle && largest>=145) return Shape.HalfCircle;
        if(largest>150) return Shape.Switchback;
        if(bends==2 && turn<145) return Shape.Swerve;
        if(largest>100) return Shape.Zigzag;
        if(bends>=4) return Shape.Ripple;
        return Shape.Wave;
    }

    // Compare the sampled outline in local coordinates, ignoring rotation, mirror and direction.
    bool HasVariedOutlines(int total)
    {
        const int samples=12;
        var peaks=new float[Chains.Count];
        var profiles=new float[Chains.Count][];
        for(int i=0;i<Chains.Count;i++)
        {
            var path=Chains[i];
            var axis=(path.Last()-path[0]).normalized;
            var normal=new Vector2(-axis.y,axis.x);
            var profile=profiles[i]=new float[samples+1];
            float peak=0;
            for(int j=1;j<samples;j++)
            {
                float index=j*(path.Count-1f)/samples;
                int k=(int)index;
                float offset=Vector2.Dot(Vector2.Lerp(path[k],path[k+1],index-k)-path[0],normal);
                profile[j]=offset;
                peak=Mathf.Max(peak,Mathf.Abs(offset));
            }
            peaks[i]=peak;
            for(int j=1;j<samples;j++) profile[j]=peak<.095f ? 0 : profile[j]/peak;
        }
        int distinct=0;
        for(int i=0;i<profiles.Length;i++)
        {
            int matches=0, matchedTiles=0;
            for(int k=0;k<profiles.Length;k++)
            {
                if(Mathf.Abs(peaks[i]-peaks[k])>.22f) continue;
                var other=profiles[k];
                if(k==i && matches==0) distinct++;
                float direct=0, mirror=0, reverse=0, flipped=0;
                for(int j=1;j<samples;j++)
                {
                    float v=profiles[i][j];
                    direct+=Mathf.Abs(v-other[j]);
                    mirror+=Mathf.Abs(v+other[j]);
                    reverse+=Mathf.Abs(v-other[samples-j]);
                    flipped+=Mathf.Abs(v+other[samples-j]);
                }
                if(Mathf.Min(Mathf.Min(direct,mirror),Mathf.Min(reverse,flipped))<.060f*(samples-1))
                {
                    matches++;
                    matchedTiles+=Chains[k].Count;
                }
            }
            if(matches>ShapeLimit*Chains.Count || matchedTiles>ShapeLimit*total) return false;
        }
        return distinct>=MinimumShapes;
    }

    static bool WaveLike(Shape s) => s==Shape.Wave || s==Shape.Ripple ||
        s==Shape.Zigzag || s==Shape.Swerve || s==Shape.Switchback;
    const float WaveLimit=.30f;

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
        for(int i=0;i<Chains.Count;i++)
        {
            var line=Chains[i];
            foreach(var point in line)
            {
                int group=groups[i], bit=1<<group;
                total++;
                int x=Mathf.FloorToInt((point.x+size.x/2)/cell);
                int y=Mathf.FloorToInt((point.y+size.y/2)/cell);
                for(int a=Mathf.Max(0,x-radius);a<=Mathf.Min(columns-1,x+radius);a++)
                for(int b=Mathf.Max(0,y-radius);b<=Mathf.Min(rowsTotal-1,y+radius);b++)
                {
                    if((covered[a,b]&bit)!=0) continue;
                    if(covered[a,b]==0) filled++;
                    covered[a,b]|=bit;
                    cells[group]++;
                }
            }
        }
        if (shapes.Count<MinimumShapes) return false;
        // Count shared cells only once across straight, S and U tracks.
        int similarMask=0;
        for(int i=0;i<count;i++)
            if(shapes[i]==Shape.Straight || shapes[i]==Shape.Swerve ||
               shapes[i]==Shape.Arch || shapes[i]==Shape.Horseshoe)
                similarMask|=1<<i;
        int waveMask=0;
        for(int i=0;i<count;i++) if(WaveLike(shapes[i])) waveMask|=1<<i;
        int similarArea=0,waveArea=0;
        foreach(int mask in covered)
        {
            if((mask&similarMask)!=0) similarArea++;
            if((mask&waveMask)!=0) waveArea++;
        }
        if(waveArea>WaveLimit*filled) return false;
        if(similarArea>ShapeLimit*filled) return false;
        var shares=new Dictionary<Shape,float>();
        for(int i=0;i<count;i++)
        {
            float share=(float)cells[i]/filled;
            if(share>ShapeLimit) return false;
            shares.Add(shapes[i],share);
        }
        if (!HasVariedOutlines(total)) return false;
        Summary=new Usage(shares);
        Coverage=(float)filled/(columns*rowsTotal);
        return Coverage>=MinimumCoverage;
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
    // Draw in panel-local coordinates. Resample with the same spacing as every other path.
    void RoundPath(float width,float height,Shape type)
    {
        float small=Mathf.Min(width,height), large=Mathf.Max(width,height);
        float outer=small*.5f-.45f;
        var path=new List<Vector2>();
        if(type==Shape.HalfCircle)
        {
            // Nested semicircles joined by a smooth return at alternating ends.
            float r=Mathf.Min(large*.5f-.45f,small-1.04f);
            int count=Mathf.Max(1,1+Mathf.FloorToInt((r-.75f)/1.09f));
            float baseline=-small*.5f+.63f;
            for(int k=0;k<count;k++)
            {
                float side=k%2==0 ? 1 : -1;
                float radius=r-k*1.09f;
                for(int j=0;j<=120;j++)
                {
                    float a=j*Mathf.PI/120;
                    path.Add(new Vector2(side*radius*Mathf.Cos(a),baseline+radius*Mathf.Sin(a)));
                }
                if(k+1==count) break;
                for(int j=1;j<48;j++)
                {
                    float a=j*Mathf.PI/48;
                    path.Add(new Vector2(-side*(radius-.545f+.545f*Mathf.Cos(a)),baseline-.545f*Mathf.Sin(a)));
                }
            }
            if(height>width)
                for(int i=0;i<path.Count;i++) path[i]=new Vector2(path[i].y,path[i].x);
        }
        else
        {
            bool spiral=type==Shape.Spiral;
            float turns=spiral ? Mathf.Clamp((outer-.74f)/.82f,1.5f,3f)
                : Mathf.Max(1,1+Mathf.FloorToInt((outer-.78f)/.94f))-.14f;
            float phase=random.Next(4)*Mathf.PI*.5f;
            int steps=Mathf.CeilToInt(turns*240);
            for(int j=0;j<=steps;j++)
            {
                float t=turns*j/steps;
                float a=phase+2*Mathf.PI*t;
                // Rings stay circular except for a short transition at the opening.
                float shrink=spiral ? (outer-.74f)*t/turns :
                    .94f*Mathf.Min(Mathf.Floor(turns),Mathf.Floor(t)+Mathf.SmoothStep(0,1,(t%1f-.68f)/.32f));
                float radius=outer-shrink;
                float stretch=type==Shape.Oval ? (large-small)*.5f*radius/outer : 0;
                path.Add(new Vector2((radius+(width>height?stretch:0))*Mathf.Cos(a),
                    (radius+(height>width?stretch:0))*Mathf.Sin(a)));
            }
        }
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

    // Grow independent paths in board coordinates. Only add a path if its
    // predecessors can fall before it; never insert a synthetic dependency.
    sealed class ShapePlanner
    {
        readonly CampaignLayout layout;
        readonly DominoBlockingCalculator physics;
        readonly Vector3 tile;
        readonly Vector2 bounds;
        readonly float cell;
        readonly int radius,cols,rows;
        readonly int[,] coverage,stamp;
        readonly System.Random rng;
        readonly List<int> depths=new(), solos=new(), roots=new(), uses=new();
        readonly List<HashSet<int>> ancestors=new();
        readonly List<int> forks=new();
        readonly List<Vector2> path=new();
        readonly HashSet<int> hits=new();
        readonly Dictionary<Vector2Int,List<(Footprint stand,Footprint sweep,int owner)>> grid=new();
        int filled,serial,joins;
        readonly float bin;
        int conflict;

        public ShapePlanner(CampaignLayout layout,Vector2 size,float cell,int radius,
            DominoBlockingCalculator physics,Vector3 tile)
        {
            this.layout=layout; this.physics=physics; this.tile=tile;
            this.cell=cell; this.radius=radius; rng=layout.random;
            bounds=size*.5f;
            cols=Mathf.CeilToInt(size.x/cell); rows=Mathf.CeilToInt(size.y/cell);
            coverage=new int[cols,rows]; stamp=new int[cols,rows];
            bin=tile.y*Mathf.Max(1,physics.fallDistanceMultiplier)+tile.x+tile.z+2*physics.fallSweepPadding;
        }

        float Range(float a,float b)=>Mathf.Lerp(a,b,(float)rng.NextDouble());
        static Vector2 Normal(Vector2 v)=>new(-v.y,v.x);
        static Vector2 Rotate(Vector2 v,float rad)=>v*Mathf.Cos(rad)+Normal(v)*Mathf.Sin(rad);

        int Paint(List<Vector2> points,int change)
        {
            int gain=0;
            serial++;
            foreach(var p in points)
            {
                int x=Mathf.FloorToInt((p.x+bounds.x)/cell);
                int y=Mathf.FloorToInt((p.y+bounds.y)/cell);
                for(int i=Mathf.Max(0,x-radius);i<=Mathf.Min(cols-1,x+radius);i++)
                for(int j=Mathf.Max(0,y-radius);j<=Mathf.Min(rows-1,y+radius);j++)
                {
                    if(stamp[i,j]==serial) continue;
                    stamp[i,j]=serial;
                    if(coverage[i,j]==0) gain++;
                    coverage[i,j]+=change;
                    if(change<0 && coverage[i,j]==0) filled--;
                }
            }
            return gain;
        }

        // Same boxes, tangent and swept footprint as PreviewContacts.
        bool Contacts(List<Vector2> points,int owner,int ignore=-1)
        {
            hits.Clear();
            float limit=0;
            for(int step=0;step<points.Count;step++)
            {
                int i=owner<0 ? points.Count-1-step : step;
                int a=Mathf.Max(0,i-1),b=Mathf.Min(points.Count-1,i+1);
                var tangent=(points[b]-points[a]).normalized;
                var direction=(points[b]-points[b-1]).normalized;
                var stand=new Footprint(points[i],tangent,tile.x/2,tile.z/2);
                var sweep=physics.Sweep(stand,direction,tile.y,ref limit);
                var key=Vector2Int.FloorToInt(points[i]/bin);
                if(owner>=0)
                {
                    if(!grid.TryGetValue(key,out var bucket)) grid[key]=bucket=new();
                    bucket.Add((stand,sweep,owner));
                    continue;
                }
                for(int x=-1;x<=1;x++)
                for(int y=-1;y<=1;y++)
                {
                    if(!grid.TryGetValue(key+new Vector2Int(x,y),out var near)) continue;
                    foreach(var old in near)
                    {
                        if(old.owner==ignore) continue;
                        if(stand.TooCloseForPlacement(old.stand,physics.fallSweepPadding))
                        {
                            conflict=i;
                            return false;
                        }
                        if(!sweep.Touches(old.sweep)) continue;
                        if(old.sweep.Touches(stand)) { conflict=i; return false; }
                        if(sweep.Touches(old.stand)) hits.Add(old.owner);
                    }
                }
            }
            return true;
        }

        // Generate a turn sequence before choosing the anchor. Grow dependent
        // paths backwards from a nearby tile, leaving room for the first push.
        Shape design;
        // Sample at the domino pitch, leaving an opening for the last tile's sweep.
        bool RoundStart(Shape type)
        {
            float pitch=layout.spacing;
            float r=type==Shape.Spiral ? .86f : Range(1.02f,1.86f);
            float growth=type==Shape.Spiral ? Range(.125f,.154f) : 0;
            float arc=type==Shape.HalfCircle ? Mathf.PI :
                type==Shape.Circle ? 2*Mathf.PI-1.42f/r : Range(8.1f,10.7f);
            float phase=Range(0,2*Mathf.PI);
            float sign=rng.Next(2)==0 ? -1 : 1;
            path.Clear();
            float angle=0;
            Vector2 lo=Vector2.positiveInfinity, hi=Vector2.negativeInfinity;
            while(angle<=arc && path.Count<layout.LineLimit)
            {
                float radius=r+growth*angle;
                var v=Rotate(Vector2.right,phase+sign*angle)*radius;
                path.Add(v);
                lo=Vector2.Min(lo,v);
                hi=Vector2.Max(hi,v);
                angle+=pitch/Mathf.Sqrt(radius*radius+growth*growth);
            }
            if(path.Count<7 || (type==Shape.Spiral && angle<7.5f)) return false;
            var margin=bounds-Vector2.one*.32f;
            if(hi.x-lo.x>2*margin.x || hi.y-lo.y>2*margin.y) return false;
            var offset=new Vector2(Range(-margin.x-lo.x,margin.x-hi.x),
                Range(-margin.y-lo.y,margin.y-hi.y));
            for(int i=0;i<path.Count;i++) path[i]+=offset;
            return true;
        }

        bool CornerStart(int index,int maxLength)
        {
            float r=Range(.86f,1.48f);
            int arc=Mathf.CeilToInt(Mathf.PI*r*.5f/layout.spacing);
            int leg=rng.Next(3,Mathf.Max(4,Mathf.Min(18,(maxLength-arc)/2+1)));
            int other=rng.Next(3,Mathf.Max(4,Mathf.Min(18,maxLength-arc-leg+1)));
            float sx=(index&1)==0?1:-1,sy=(index&2)==0?1:-1;
            var origin=new Vector2(bounds.x-Range(.29f,.49f),bounds.y-Range(.29f,.49f));
            path.Clear();
            for(int j=-leg;j<=arc+other;j++)
            {
                float a=Mathf.Clamp(j*layout.spacing/r,0,Mathf.PI*.5f);
                float x=origin.x-r+r*Mathf.Sin(a)+Mathf.Min(0,j)*layout.spacing;
                float y=origin.y-r+r*Mathf.Cos(a)-Mathf.Max(0,j*layout.spacing-r*Mathf.PI*.5f);
                path.Add(new Vector2(x*sx,y*sy));
            }
            // Resample the tangent junctions as well.
            layout.AddRun(path);
            path.Clear();
            path.AddRange(layout.runs.Last());
            layout.runs.RemoveAt(layout.runs.Count-1);
            if(rng.Next(2)==0) path.Reverse();
            design=Shape.Elbows;
            return path.Count>=7 && path.Count<=layout.LineLimit;
        }

        bool Trace(bool start,int trial,int maxLength)
        {
            int kind=rng.Next(8);
            int length=rng.Next(7,maxLength+1);
            float bend=Range(.17f,.42f)*(rng.Next(2)==0?1:-1);
            int period=rng.Next(4,10);
            Vector2 p,dir;
            int count=layout.Chains.Count;
            design=Shape.Wave;
            if(layout.TargetStarts<=6 && count<2 && trial<30)
            {
                // Put the first two starter faces within reach of a shared approach.
                // Leave both sides of the junction open for later branches.
                Vector2 origin,axis;
                if(count==0)
                {
                    origin=new Vector2(Range(-.42f,.42f)*bounds.x,Range(-.42f,.42f)*bounds.y);
                    axis=Rotate(Vector2.right,Range(0,2*Mathf.PI));
                }
                else
                {
                    var first=layout.Chains[0];
                    axis=(first[0]-first[1]).normalized;
                    origin=first[0]+.36f*axis;
                }
                design=Shape.HalfCircle;
                path.Clear();
                float rate=Range(.19f,.31f)*Mathf.Sign(bend);
                for(int k=0;k<14;k++)
                {
                    if(Mathf.Abs(origin.x)>bounds.x-.3f || Mathf.Abs(origin.y)>bounds.y-.3f) break;
                    path.Add(origin);
                    origin+=axis*layout.spacing;
                    if(k>=2) axis=Rotate(axis,rate);
                }
                return path.Count>=7;
            }
            if(start && count<Mathf.Min(3,layout.TargetStarts-2) && trial<12)
                return CornerStart(count,maxLength);
            bool paired=count%2==1 && count/2<layout.MinimumMulti && trial<25;
            if(start && !paired && trial<18 && (count%2!=0 || count/2>=layout.MinimumMulti || trial>=12))
            {
                design=trial%3==0 ? Shape.Circle : trial%3==1 ? Shape.HalfCircle : Shape.Spiral;
                if(!RoundStart(design)) return false;
                if(design==Shape.Spiral) path.Reverse();
                return true;
            }
            // Nearby diverging starts leave a natural contact point for a later join.
            if(start && paired)
            {
                var other=layout.Chains[count-1];
                dir=(other[0]-other[1]).normalized;
                p=other[0]+dir*.36f;
                dir=Rotate(dir,Range(-.35f,.35f));
            }
            else if(start)
            {
                p=new Vector2(Range(-bounds.x+.6f,bounds.x-.6f),Range(-bounds.y+.6f,bounds.y-.6f));
                dir=Rotate(Vector2.right,Range(0,2*Mathf.PI));
            }
            else if(joins<layout.MinimumMulti && trial<12 && layout.TargetStarts>=2)
            {
                int pair=rng.Next(Mathf.Min(layout.TargetStarts/2,layout.MinimumMulti))*2;
                var a=layout.Chains[pair][0];
                var b=layout.Chains[pair+1][0];
                dir=Normal((b-a).normalized)*(rng.Next(2)==0?1:-1);
                p=(a+b)*.5f+dir*Range(.6f,1f);
            }
            else
            {
                int parent=rng.Next(layout.Chains.Count);
                var line=layout.Chains[parent];
                int at=rng.Next(line.Count-1);
                dir=Normal((line[at+1]-line[at]).normalized)*(rng.Next(2)==0?1:-1);
                dir=Rotate(dir,Range(-.56f,.56f));
                p=line[at]+dir*Range(.55f,1.09f);
                if(trial%5==0)
                {
                    dir=(line[0]-line[1]).normalized;
                    p=line[0]+dir*Range(.58f,.92f);
                }
            }
            // Grow an open arc away from the contact, then reverse it so the
            // terminal domino still faces the intended physical blocker.
            if(!start && trial%4==1)
            {
                kind=2;
                design=trial%8==1 ? Shape.Circle : Shape.HalfCircle;
                bend=Range(.22f,.345f)*Mathf.Sign(bend);
                length=design==Shape.Circle ? Mathf.CeilToInt(5f/Mathf.Abs(bend))+1 :
                    Mathf.RoundToInt(Mathf.PI/Mathf.Abs(bend))+1;
            }
            var preferred=trial%2==0 ? layout.focus : layout.accent;
            if(!start && layout.MinimumBlocked>=40 && trial%3==0)
            {
                // Build a compact arc backwards from its contact. Its last
                // sampled bend becomes the first push when the path reverses.
                if(trial%12==3)
                {
                    // Vary inflection position and bend depth in small spaces.
                    path.Clear();
                    design=Shape.Wave;
                    int pivot=rng.Next(2,5);
                    for(int j=0;j<9;j++)
                    {
                        if(Mathf.Abs(p.x)>bounds.x-.27f || Mathf.Abs(p.y)>bounds.y-.27f) return false;
                        path.Add(p);
                        p+=dir*layout.spacing;
                        dir=Rotate(dir,Mathf.Sign(bend)*(j<pivot ? 1 : -1)*Range(.37f,.54f));
                        if(j==5) dir=Rotate(dir,Mathf.Sign(bend)*.2f);
                        if(j==6) dir=Rotate(dir,Mathf.Sign(bend)*.2f);
                    }
                    path.Reverse();
                    return true;
                }
                bool loop=trial%2==0;
                design=loop ? Shape.Circle : Shape.HalfCircle;
                int countArc=loop ? rng.Next(11,13) : rng.Next(7,10);
                float step=Mathf.Min(.6f,((loop ? Range(4.7f,5.1f) : Range(2.8f,3.25f))-.32f)/(countArc-3));
                path.Clear();
                for(int j=0;j<countArc;j++)
                {
                    if(Mathf.Abs(p.x)>bounds.x-.27f || Mathf.Abs(p.y)>bounds.y-.27f) return false;
                    path.Add(p);
                    p+=dir*layout.spacing;
                    dir=Rotate(dir,Mathf.Sign(bend)*(j==countArc-3 ? .32f : Mathf.Min(.61f,step*Range(.75f,1.25f))));
                }
                path.Reverse();
                return true;
            }
            if(trial%5<2 && design==Shape.Wave)
            {
                float sign=Mathf.Sign(bend);
                switch(preferred)
                {
                    case Shape.Straight: kind=0; break;
                    case Shape.Elbows: kind=1; break;
                    case Shape.Wave: kind=4; break;
                    case Shape.Swerve:
                        kind=8; period=rng.Next(5,9);
                        bend=sign*1.15f/period;
                        length=2*period+2;
                        break;
                    case Shape.Horseshoe:
                        kind=9; period=rng.Next(3,7);
                        length=2*period+12;
                        bend=sign*Mathf.PI/10;
                        break;
                }
            }
            if(kind==0 || kind==1 || kind==9)
                dir=Mathf.Abs(dir.x)>Mathf.Abs(dir.y) ? Vector2.right*Mathf.Sign(dir.x) : Vector2.up*Mathf.Sign(dir.y);
            path.Clear();
            float margin=.28f;
            for(int j=0;j<length;j++)
            {
                if(Mathf.Abs(p.x)>bounds.x-margin || Mathf.Abs(p.y)>bounds.y-margin) break;
                bool close=false;
                for(int k=0;k<path.Count-3;k++)
                    if((path[k]-p).sqrMagnitude<.46f) { close=true; break; }
                if(close) break;
                path.Add(p);
                if(j>0)
                {
                    float turn=kind switch {
                        0=>0f,
                        1=>j>period && j<=period+5 ? Mathf.Sign(bend)*Mathf.PI/10 : 0,
                        8=>j<=period ? bend : -bend,
                        9=>j>period && j<=period+10 ? bend : 0,
                        2=>bend,
                        3=>bend/(1+j*.045f),
                        4=>bend*Mathf.Sin(j*Mathf.PI/period),
                        5=>j%period<4 ? bend : 0,
                        6=>bend*(j/period%2==0?1:-1),
                        _=>j<period ? bend : -.65f*bend
                    };
                    dir=Rotate(dir,Mathf.Clamp(turn,-.37f,.37f));
                }
                p+=dir*layout.spacing;
            }
            if(!start) path.Reverse();
            if(kind==2 && path.Count>=9 && Mathf.Abs(bend)*(path.Count-2)>2.6f && Mathf.Abs(bend)*(path.Count-2)<3.6f) design=Shape.HalfCircle;
            return path.Count>=7;
        }

        // Try short arcs through remaining uncovered cells instead of relying
        // on a random parent to point back into a small pocket.
        bool GapArc()
        {
            int x=0,y=0;
            for(int j=0;j<32;j++)
            {
                x=rng.Next(cols); y=rng.Next(rows);
                if(coverage[x,y]==0) break;
            }
            var p=new Vector2((x+.5f)*cell,(y+.5f)*cell)-bounds;
            p.x=Mathf.Clamp(p.x,-bounds.x+.39f,bounds.x-.39f);
            p.y=Mathf.Clamp(p.y,-bounds.y+.39f,bounds.y-.39f);
            float heading=Range(0,Mathf.PI*2);
            if(Mathf.Abs(p.x)>bounds.x-.65f) heading=Mathf.PI*.5f+rng.Next(2)*Mathf.PI;
            else if(Mathf.Abs(p.y)>bounds.y-.65f) heading=rng.Next(2)*Mathf.PI;
            float turn=Range(-.35f,.35f);
            bool semicircle=rng.Next(4)!=0;
            if(layout.TargetStarts<=6 && rng.Next(4)==0)
            {
                // Short open circle, with a shallower lead-in and an open exit.
                design=Shape.Circle;
                float sign=Mathf.Sign(turn);
                float step=Range(.47f,.55f);
                var axis=Rotate(Vector2.right,heading);
                path.Clear();
                for(int j=0;j<11;j++)
                {
                    path.Add(p);
                    p+=axis*layout.spacing;
                    axis=Rotate(axis,sign*(j==0 ? .33f : step));
                }
                var shift=path[0]-path[rng.Next(11)];
                for(int j=0;j<path.Count;j++)
                {
                    path[j]+=shift;
                    if(Mathf.Abs(path[j].x)>bounds.x-.26f || Mathf.Abs(path[j].y)>bounds.y-.26f) return false;
                }
                return true;
            }
            if(semicircle && rng.Next(4)!=0)
            {
                // A compact return fits a pocket without repeating another short elbow.
                int count=rng.Next(7,10);
                float first=Range(.28f,.37f);
                float step=Mathf.Min(.60f,(Range(2.95f,3.4f)-first)/(count-3));
                float skew=Range(-.23f,.23f);
                float sign=Mathf.Sign(turn);
                var dir=Rotate(Vector2.right,heading);
                path.Clear();
                path.Add(Vector2.zero);
                for(int j=1;j<count;j++)
                {
                    if(j>1) dir=Rotate(dir,sign*(j==2 ? first :
                        Mathf.Clamp(step+skew*(2f*(j-3)/Mathf.Max(1,count-4)-1),.12f,.61f)));
                    path.Add(path[j-1]+dir*layout.spacing);
                }
                var shift=p-path[rng.Next(count)];
                for(int j=0;j<count;j++)
                {
                    path[j]+=shift;
                    if(Mathf.Abs(path[j].x)>bounds.x-.26f || Mathf.Abs(path[j].y)>bounds.y-.26f) return false;
                }
                design=Shape.HalfCircle;
                return true;
            }
            if(semicircle) turn=Mathf.Sign(turn)*.37f;
            if(!semicircle && rng.Next(2)==0)
            {
                // Offset bends keep short gap fillers from sharing one circular outline.
                path.Clear();
                design=Shape.Wave;
                var dir=Rotate(Vector2.right,heading);
                int flip=rng.Next(3,6);
                float sign=rng.Next(2)==0 ? 1 : -1;
                for(int j=0;j<7;j++)
                {
                    path.Add(p);
                    dir=Rotate(dir,sign*(j<flip ? 1 : -1)*Range(.22f,j<2?.36f:.58f));
                    p+=dir*layout.spacing;
                }
                var shift=path[0]-path[rng.Next(7)];
                for(int j=0;j<path.Count;j++)
                {
                    path[j]+=shift;
                    if(Mathf.Abs(path[j].x)>bounds.x-.26f || Mathf.Abs(path[j].y)>bounds.y-.26f) return false;
                }
                return true;
            }
            int pivot=rng.Next(7);
            path.Clear();
            design=semicircle ? Shape.HalfCircle : Shape.Elbows;
            for(int j=0;j<(semicircle?10:7);j++)
            {
                float a=(j-pivot)*turn*.5f;
                var point=p+Rotate(Vector2.right,heading+a)*(layout.spacing*(j-pivot)*
                    (Mathf.Abs(a)<.001f ? 1 : Mathf.Sin(a)/a));
                if(Mathf.Abs(point.x)>bounds.x-.26f || Mathf.Abs(point.y)>bounds.y-.26f) return false;
                path.Add(point);
            }
            return true;
        }

        bool AddBest(int maxLength,bool gaps=false)
        {
            int index=layout.Chains.Count;
            var used=new int[32];
            int waves=0,simple=0;
            for(int i=0;i<index;i++)
            {
                var familyUsed=layout.shapes[i];
                int tiles=layout.Chains[i].Count;
                used[(int)familyUsed]+=tiles;
                if(WaveLike(familyUsed)) waves+=tiles;
                if(familyUsed==Shape.Straight || familyUsed==Shape.Swerve ||
                    familyUsed==Shape.Arch || familyUsed==Shape.Horseshoe) simple+=tiles;
            }
            float budget=cols*rows*cell*cell/(layout.spacing*1.36f);
            bool start=index<layout.TargetStarts;
            float best=0;
            List<Vector2> winner=null;
            HashSet<int> parents=null;
            Shape family=Shape.Straight;
            for(int trial=0;trial<(gaps ? 240 : index<18 ? 36 : 64);trial++)
            {
                if(gaps ? !GapArc() : !Trace(start,trial,maxLength)) continue;
                if(DiagonalRun(path)) continue;
                if(!Contacts(path,-1))
                {
                    if(start || path.Count-conflict-1<7) continue;
                    path.RemoveRange(0,conflict+1);
                    // Trimming can move an interior bend to the starter.
                    if(Vector2.Angle(path[1]-path[0],path[2]-path[1])>FirstTurnLimit) continue;
                    if(!Contacts(path,-1)) continue;
                }
                if(start!=(hits.Count==0)) continue;
                int gain=Paint(path,0);
                if(gain<4 && (index>=layout.MinimumBlocked+layout.TargetStarts || gain==0)) continue;
                if(hits.Count>1)
                    foreach(int p in hits.ToArray()) hits.ExceptWith(ancestors[p]);
                if(hits.Any(p=>depths[p]>=layout.DepthLimit)) continue;
                if(!start)
                {
                    int parent=hits.First();
                    if(hits.Count==1 && solos[parent]>=5) continue;
                    int source=roots[parent];
                    if(source>=0 && uses[source]>=5 && hits.All(p=>roots[p]==source)) continue;
                }
                var shape=VisualFamily(path,design);
                float score=gain*(layout.shapes.Contains(shape)?1f:1.35f);
                if(shape==Shape.Straight || shape==Shape.Swerve || shape==Shape.Arch || shape==Shape.Horseshoe)
                    score*=.72f;
                if(start && index<2 && layout.TargetStarts<=6 && trial<30) score*=10;
                if(start && trial<12 && design==Shape.Elbows) score*=layout.Featured(Shape.Elbows) ? 3f : 1.25f;
                if(shape==Shape.Elbows && used[(int)shape]>.16f*budget) score*=.36f;
                if(shape==Shape.HalfCircle && used[(int)shape]<.19f*budget) score*=1.65f;
                if(layout.TargetStarts<=6)
                {
                    if(shape==Shape.Circle && used[(int)shape]<.17f*budget) score*=3;
                    if(shape==Shape.Spiral && used[(int)shape]<.14f*budget) score*=2;
                    if(shape==Shape.Elbows && used[(int)shape]>.13f*budget) score*=.3f;
                    if(shape==Shape.Horseshoe || shape==Shape.Arch || shape==Shape.Straight) score*=.55f;
                }
                if(layout.MinimumBlocked>40 && !start)
                {
                    score/=Mathf.Sqrt(path.Count);
                    if(shape==Shape.Circle) score*=1.6f;
                    if(WaveLike(shape) && waves<.13f*budget) score*=1.7f;
                    if(hits.Any(p=>roots[p]<0 && depths[p]<5)) score*=1.6f;
                    if(index<layout.MinimumBlocked && layout.MinimumBlocked>=60)
                        score*=Mathf.Min(1,8f/path.Count);
                }
                if(layout.Featured(shape))
                {
                    float goal=layout.focus==layout.accent ? .24f : .15f;
                    score*=Mathf.Lerp(3.6f,1,Mathf.Clamp01(used[(int)shape]/(budget*goal)));
                }
                else if(shape==Shape.Circle || shape==Shape.Spiral || shape==Shape.HalfCircle)
                    score*=used[(int)shape]==0 ? .88f : .48f;
                score*=Mathf.Lerp(1,.08f,Mathf.InverseLerp(.14f,.29f,(used[(int)shape]+path.Count)/budget));
                if(WaveLike(shape)) score*=Mathf.Lerp(1.2f,.08f,Mathf.InverseLerp(.12f,.24f,(waves+path.Count)/budget));
                if(shape==Shape.Straight || shape==Shape.Swerve || shape==Shape.Arch || shape==Shape.Horseshoe)
                    score*=Mathf.Lerp(1,.08f,Mathf.InverseLerp(.15f,.28f,(simple+path.Count)/budget));
                if(hits.Count>=2) score*=joins<layout.MinimumMulti ? 6f : Mathf.Lerp(.75f,2.5f,layout.pressure);
                if(!start)
                {
                    int depth=hits.Max(p=>depths[p]);
                    score*=Mathf.Lerp(1f/(1+.3f*depth),1+.22f*Mathf.Min(depth,layout.DepthLimit-depth),layout.pressure);
                }
                if(hits.Any(p=>forks[p]==1)) score*=1.18f;
                if(score<=best) continue;
                best=score;
                winner=new List<Vector2>(path);
                parents=new HashSet<int>(hits);
                family=shape;
            }
            if(winner==null) return false;
            var before=new HashSet<int>(parents);
            foreach(int p in parents) { before.UnionWith(ancestors[p]); forks[p]++; }
            int root=start ? index : roots[parents.First()];
            if(!start && parents.Any(p=>roots[p]!=root)) root=-1;
            if(!start && root>=0) uses[root]++;
            if(parents.Count>1) joins++;
            uses.Add(0); forks.Add(0); roots.Add(root);
            solos.Add(parents.Count==1 ? solos[parents.First()]+1 : 0);
            depths.Add(start ? 1 : 1+parents.Max(p=>depths[p]));
            ancestors.Add(before);
            layout.groups.Add(layout.shapes.Count);
            layout.shapes.Add(family);
            layout.Chains.Add(winner);
            filled+=Paint(winner,1);
            Contacts(winner,index);
            return true;
        }

        void Undo()
        {
            int i=layout.Chains.Count-1;
            Paint(layout.Chains[i],-1);
            foreach(var bucket in grid.Values)
                while(bucket.Count>0 && bucket[bucket.Count-1].owner==i) bucket.RemoveAt(bucket.Count-1);
            if(roots[i]>=0 && roots[i]!=i) uses[roots[i]]--;
            foreach(int p in ancestors[i])
                if(!ancestors[i].Any(q=>ancestors[q].Contains(p))) forks[p]--;
            if(solos[i]==0 && depths[i]>1) joins--;
            ancestors.RemoveAt(i); depths.RemoveAt(i); solos.RemoveAt(i);
            roots.RemoveAt(i); forks.RemoveAt(i); uses.RemoveAt(i);
            layout.Chains.RemoveAt(i); layout.groups.RemoveAt(i); layout.shapes.RemoveAt(i);
        }

        // Extend the starter end only; the terminal contact and unlock order stay put.
        bool FillEdges()
        {
            int target=Mathf.CeilToInt(cols*rows*MinimumCoverage);
            int desired=layout.MinimumBlocked>=60 ? target+Mathf.CeilToInt(.012f*cols*rows) : target;
            for(int pass=0;pass<3 && filled<desired;pass++)
            {
                bool moved=false;
                for(int i=layout.Chains.Count-1;i>=0 && filled<desired;i--)
                {
                    var line=layout.Chains[i];
                    int room=Mathf.Min(9,layout.LineLimit-line.Count);
                    if(room<1) continue;
                    int best=0;
                    List<Vector2> extension=null;
                    for(int trial=0;trial<14;trial++)
                    {
                        path.Clear();
                        var p=line[0];
                        var dir=(line[0]-line[1]).normalized;
                        float turn=Range(-.34f,.34f);
                        for(int j=0;j<room;j++)
                        {
                            dir=Rotate(dir,j==0 ? Range(-.36f,.36f) : turn);
                            p+=dir*layout.spacing;
                            if(Mathf.Abs(p.x)>bounds.x-.26f || Mathf.Abs(p.y)>bounds.y-.26f) break;
                            bool close=false;
                            for(int k=2;k<line.Count;k++)
                                if((p-line[k]).sqrMagnitude<.42f) { close=true; break; }
                            if(close) break;
                            path.Add(p);
                        }
                        if(path.Count==0) continue;
                        path.Reverse();
                        path.Add(line[0]);
                        if(DiagonalRun(path) || Paint(path,0)<=best) continue;
                        while(path.Count>=2)
                        {
                            bool ok=Contacts(path,-1,i);
                            if(ok && hits.Count==0)
                            {
                                int gain=Paint(path,0);
                                if(gain>best) { best=gain; extension=new List<Vector2>(path); }
                                break;
                            }
                            path.RemoveRange(0,ok ? 1 : conflict+1);
                        }
                    }
                    if(extension==null) continue;
                    moved=true;
                    Paint(line,-1);
                    extension.RemoveAt(extension.Count-1);
                    line.InsertRange(0,extension);
                    filled+=Paint(line,1);
                    foreach(var bucket in grid.Values) bucket.RemoveAll(item=>item.owner==i);
                    Contacts(line,i);
                }
                if(!moved) break;
            }
            return filled>=target;
        }

        // On dense boards use existing safe stretches for the last few lines.
        // Keep all positions and let the full contact graph revalidate each split.
        bool FinishDense(int minimum)
        {
            if(joins<layout.MinimumMulti || forks.Count(n=>n>=2)<layout.MinimumBranches) return false;
            if(layout.Chains.Count+14<minimum || !FillEdges()) return false;
            while(layout.Chains.Count<minimum)
            {
                int chosen=-1,cut=0;
                float best=float.MaxValue;
                for(int i=0;i<layout.Chains.Count;i++)
                {
                    var line=layout.Chains[i];
                    for(int j=7;j<=line.Count-7;j++)
                    {
                        float turn=Vector2.Angle(line[j+1]-line[j],line[j+2]-line[j+1]);
                        if(turn>FirstTurnLimit) continue;
                        float cost=turn+Mathf.Abs(j-.5f*line.Count)+
                            Vector2.Angle(line[j]-line[j-1],line[j-1]-line[j-2]);
                        if(i<depths.Count)
                        {
                            // Prefer cuts that do not lengthen downstream routes.
                            if(depths[i]>=layout.DepthLimit || solos[i]>=5) continue;
                            cost+=depths[i]+solos[i]*2+forks[i]*12;
                        }
                        else cost+=30;
                        if(cost>=best) continue;
                        best=cost;
                        chosen=i;
                        cut=j;
                    }
                }
                if(chosen<0) return false;
                var current=layout.Chains[chosen];
                layout.Chains.Add(current.GetRange(cut,current.Count-cut));
                current.RemoveRange(cut,current.Count-cut);
                layout.groups.Add(layout.groups[chosen]);
            }
            return true;
        }

        public bool Build()
        {
            int minimum=layout.TargetStarts+layout.MinimumBlocked;
            int length=Mathf.Clamp(Mathf.RoundToInt(Mathf.Lerp(1250,920,layout.pressure)/minimum),9,layout.LineLimit);
            int retries=5;
            while(layout.Chains.Count<Mathf.Max(68,minimum+16))
            {
                if(layout.Chains.Count>=minimum && filled>=cols*rows*MinimumCoverage &&
                    joins>=layout.MinimumMulti && forks.Count(n=>n>=2)>=layout.MinimumBranches)
                    return true;
                if(AddBest(length)) continue;
                if(layout.Chains.Count>=layout.TargetStarts && AddBest(length,true)) continue;
                if(retries--==0 || layout.Chains.Count<2)
                    return FinishDense(minimum);
                Undo();
                Undo();
            }
            return joins>=layout.MinimumMulti && forks.Count(n=>n>=2)>=layout.MinimumBranches && FillEdges();
        }
    }

    void BuildBranches(Vector2 size,float progress,int variant,int sample)
    {
        bool rotate=random.Next(2)==0;
        if(rotate) size=new Vector2(size.y,size.x);
        bool mirrorLayout=random.Next(2)==0;
        bool flipLayout=random.Next(2)==0;
        float half=size.y/2-.35f;
        float edge=size.x/2-.35f;
        float center=(float)(random.NextDouble()-.5)*Mathf.Min(3f,edge-5f);
        float stagger=Mathf.Min(half-4.85f,2.45f);
        float upper=stagger*Mathf.Lerp(.43f,1f,(float)random.NextDouble());
        float lower=-stagger*Mathf.Lerp(.37f,1f,(float)random.NextDouble());
        float rim=-edge+.34f;
        float radius=Mathf.Lerp(.9f,variant==2 ? 2.7f : 1.28f,(float)random.NextDouble());

        // Only the junction needs two independent contact surfaces. Keep the
        // long routes single and let the neighboring regions fill the space.
        bool fork=TargetStarts>=6 && sample!=2;
        int bonus=0;
        if(fork && (sample==1 || sample==3 || sample==5))
        {
            // Some independent bands lose a start when a neighboring path reaches them.
            bonus=sample==3 ? 2 : 1;
            variant=0;
        }
        int parts=TargetStarts<=7 ? 3 : 2;

        // Two outward-facing starts meet at the head of the route. The last
        // falling tile must clear both, without a second lane along the route.
        float capY=half-.08f;
        float capWidth=0;
        for(int side=-1;fork && side<=1;side+=2)
        {
            int tiles=random.Next(7,10);
            var arm=new List<Vector2>();
            for(int j=tiles-1;j>=0;j--)
            {
                float x=.18f+j*spacing;
                arm.Add(new Vector2(center+side*x,capY));
                capWidth=Mathf.Max(capWidth,x);
            }
            Split(arm,Shape.Straight,true);
        }
        // Curve only the long horizontal approach, before sampling. A flat
        // tangent at either end keeps the elbow and the contact facing intact.
        void Approach(List<Vector2> route,Vector2 end,int style)
        {
            var start=route[route.Count-1];
            float span=Mathf.Abs(end.x-start.x);
            float rise=Mathf.Min(span*.072f,.18f+.085f*(style%4));
            if((style&4)!=0) rise=-rise;
            for(int j=1;j<=64;j++)
            {
                float t=j/64f;
                float wave=Mathf.Sin(Mathf.PI*t);
                var p=Vector2.Lerp(start,end,t);
                p.y+=rise*wave*wave;
                route.Add(p);
            }
        }
        // Regions use local coordinates: the x axis runs along the receiving
        // route, and y points away from it. Transpose vertical receivers after fitting.
        var regions=new List<(float left,float right,float y,int direction,float depth,bool transpose)>();
        bool branchingTree=sample==0 || sample==1 || sample==4 || sample==6 || sample==7;
        if(branchingTree)
        {
            var trunk=new List<Vector2>{new(center,fork ? capY-.58f : half)};
            trunk.Add(new Vector2(center,-half));
            AddRun(trunk);
            Split(runs.Last(),Shape.Straight,true,2);

            int leftCount=half>8.3f && random.Next(3)==0 ? 2 : 1;
            int rightCount=random.Next(half>8.3f ? 3 : 2);
            void Grow(int side,int count)
            {
                float width=edge-side*center;
                if(count==0)
                {
                    regions.Add((-half-.2f,half-(fork ? .77f : 0f),center,side,width,true));
                    return;
                }

                // Each cut feeds the adjacent spaces. Opposing routes in the
                // gap between two cuts share a movable boundary.
                float split=half*((float)random.NextDouble()-.5f)*.16f;
                for(int cut=0;cut<count;cut++)
                {
                    float low=cut==0 ? -half : split;
                    float high=cut==count-1 ? half : split;
                    float y=Mathf.Lerp(low,high,Mathf.Lerp(.44f,.56f,(float)random.NextDouble()));
                    bool junction=side<0 && cut==0;
                    if(junction)
                    {
                        float offset=.57f*side;
                        AddRun(new List<Vector2>{new(center+offset,y+1.3f),new(center+offset,y-1.3f)});
                        Split(runs.Last(),Shape.Straight,true);
                    }
                    float gap=junction ? 1.08f : .55f;
                    var branch=new List<Vector2>{new(center+side*gap,y)};
                    Approach(branch,new Vector2(side*edge,y),random.Next(8));
                    AddRun(branch);
                    Split(runs.Last(),Shape.Arch,true,width>10f && TargetStarts<=7 ? 2 : 1);

                    float inner=center+side*(junction ? .96f : .48f);
                    float outer=side*(edge+.25f);
                    float a=Mathf.Min(inner,outer), b=Mathf.Max(inner,outer);
                    regions.Add((a,b,y,-1,y-low,false));
                    regions.Add((a,b,y,1,high-y,false));
                }
            }
            Grow(-1,leftCount);
            Grow(1,rightCount);
        }
        else
        {
            var corner=new List<Vector2>{new(center,fork ? capY-.58f : half)};
            for(int j=0;j<=32;j++)
            {
                float a=j*Mathf.PI/64;
                corner.Add(new Vector2(center+radius,lower+radius)
                    -radius*new Vector2(Mathf.Cos(a),Mathf.Sin(a)));
            }
            Approach(corner,new Vector2(edge,lower),sample);
            AddRun(corner);
            Split(runs.Last(),Shape.Elbows,true,parts);

            // The short track runs across the hook's approach, clear of the bend.
            float reach=Mathf.Min(upper-lower+radius*.4f,2.8f);
            float bottom=upper-Mathf.Min(1.15f,reach*.45f);
            float top=Mathf.Min(half,bottom+spacing*random.Next(8,12));
            AddRun(new List<Vector2>{new(center-.57f,top),new(center-.57f,bottom)});
            Split(runs.Last(),Shape.Straight,true);

            float hookRadius=Mathf.Lerp(.95f,1.85f,(float)random.NextDouble());
            var hook=new List<Vector2>{new(center-1.08f,upper)};
            Approach(hook,new Vector2(rim+hookRadius,upper),sample^5);
            for(int j=0;j<=32;j++)
            {
                float a=j*Mathf.PI/64;
                hook.Add(new Vector2(rim+hookRadius,upper-hookRadius)
                    +hookRadius*new Vector2(-Mathf.Sin(a),Mathf.Cos(a)));
            }
            hook.Add(new Vector2(rim,-half));
            AddRun(hook);
            Split(runs.Last(),Shape.Elbows,true,parts);
            regions.Add((-edge+.38f,center-.95f,upper,1,half-upper,false));
            regions.Add((rim+.52f,center-.95f,upper,-1,half+upper,false));
            regions.Add((center+.54f,edge+.25f,lower,1,half-lower,false));
            regions.Add((center-.65f,edge+.25f,lower,-1,half+lower,false));
        }
        var motifs=new[]{Shape.Curl,Shape.Wave,Shape.Shoulder,Shape.Zigzag,Shape.Elbows,
            Shape.DoubleArch,Shape.Ripple,Shape.Dip};
        var bands=new List<(Vector2 end,Vector2 axis,float width,float height,float leftBend,float rightBend,bool isPanel,bool transpose)>();
        int panels=TargetStarts>=5 ? 3 : 2;
        if(variant==1 && TargetStarts>=6) panels=4;
        panels=Mathf.Min(panels,regions.Count);
        var panelOrder=Enumerable.Range(0,regions.Count).OrderBy(x=>random.Next()).Take(panels).ToArray();
        int regionIndex=0;
        void Region(float left,float right,float y,int direction,float depth,bool transpose)
        {
            float width=right-left;
            int count=Mathf.Max(2,Mathf.RoundToInt(width/2.20f));
            float pitch=width/count;
            // Alternate edge clusters, interior islands and freely placed panels.
            int spanCount=variant==2 && count>=3 && depth>5.3f ? 3 : 2;
            int panel=-1;
            if(panelOrder.Contains(regionIndex++))
            {
                int last=count-spanCount;
                panel=variant==1 ? (left<rim+.9f ? 0 : last) :
                    variant==3 ? last/2 : random.Next(last+1);
            }
            // Adjacent panels share a curved seam. Keep both ends fixed at the contact lanes.
            float previous=left, leftBend=0;
            for(int i=0;i<count;i++)
            {
                int boundary=i+(i==panel ? spanCount : 1);
                bool irregular=variant!=0 && boundary<count;
                float next=left+boundary*pitch+(irregular ? ((float)random.NextDouble()-.5f)*.28f : 0);
                float rightBend=irregular ? ((float)random.NextDouble()-.5f)*.84f : 0;
                float span=next-previous;
                float x=(previous+next)*.5f;
                seamVariation+=Mathf.Abs(rightBend);
                if(i==panel) i+=spanCount-1;
                float inset=fork && !transpose && direction>0 && y+depth>=half-.01f && Mathf.Abs(x-center)<capWidth+span*.5f+.28f ? .69f : 0;
                bands.Add((new Vector2(x,y+direction*.58f),Vector2.up*direction,
                    span,depth-inset-.58f,leftBend,rightBend,panel>=0 && boundary==panel+spanCount,transpose));
                previous=next;
                leftBend=rightBend;
            }
        }
        foreach(var region in regions)
            Region(region.left,region.right,region.y,region.direction,region.depth,region.transpose);
        int free=progress>.6f ? random.Next(TargetStarts-2) : Mathf.Max(0,TargetStarts-(fork ? 3 : 1)-panels+bonus), index=0;
        var openPanel=random.Next(2)==0 ? Shape.Switchback : Shape.Spiral;
        var types=(panels==4 ? new[]{Shape.Box,Shape.Spiral,Shape.Switchback,openPanel} :
            panels==2 ? new[]{Shape.Box,openPanel} : new[]{Shape.Switchback,Shape.Box,Shape.Spiral})
            .OrderBy(x=>random.Next()).ToArray();
        int panelIndex=0;
        foreach(var band in bands.OrderBy(x=>random.Next()))
        {
            if(index%motifs.Length==0) motifs=motifs.OrderBy(x=>random.Next()).ToArray();
            int kind=index++%motifs.Length;
            var shape=motifs[kind];
            List<Vector2> FitRegion(List<Vector2> path)
            {
                List<Vector2> Orient(List<Vector2> points)
                {
                    if(band.transpose)
                        for(int k=0;k<points.Count;k++) points[k]=new Vector2(points[k].y,points[k].x);
                    return points;
                }
                if(band.leftBend==0 && band.rightBend==0) return Orient(path);
                for(int j=0;j<path.Count;j++)
                {
                    var offset=path[j]-band.end;
                    float t=Mathf.Clamp01(Vector2.Dot(offset,band.axis)/band.height);
                    float bend=Mathf.Lerp(band.leftBend,band.rightBend,.5f+offset.x/band.width);
                    path[j]+=Vector2.right*(bend*4*t*(1-t));
                }
                // Restore tile spacing before line splitting and all normal physics checks.
                AddRun(path);
                return Orient(runs.Last());
            }
            if(band.isPanel)
            {
                float w=band.width,h=band.height+.5f;
                float mirror=random.Next(2)==0?1:-1;
                var type=types[panelIndex++];
                float ratio=Mathf.Max(w,h)/Mathf.Min(w,h);
                if(variant!=0 && (type==Shape.Spiral || panelIndex==1))
                {
                    if(ratio>1.32f) type=random.Next(2)==0 ? Shape.HalfCircle : Shape.Oval;
                    else type=random.Next(2)==0 ? Shape.Circle : Shape.Spiral;
                }
                if(panelIndex==1 && sample!=3 && sample!=5)
                {
                    if(focus==Shape.HalfCircle) type=focus;
                    if(ratio<1.32f && (focus==Shape.Circle || focus==Shape.Spiral)) type=focus;
                }
                if(panelIndex==2 && (accent==Shape.Circle || accent==Shape.Spiral) && ratio<=1.32f) type=accent;
                if(type==Shape.Spiral && ratio>1.36f) type=Shape.Oval;
                if(ratio<=1.32f && type==Shape.Switchback)
                    type=sample%2==0 ? Shape.Spiral : Shape.Circle;
                if(type==Shape.Spiral || type==Shape.Circle || type==Shape.Oval || type==Shape.HalfCircle)
                {
                    RoundPath(w,h,type);
                    var curve=runs.Last();
                    for(int j=0;j<curve.Count;j++)
                    {
                        var p=curve[j];
                        curve[j]=band.end+Vector2.right*(mirror*p.x)+band.axis*(h*.5f+p.y);
                    }
                    Split(FitRegion(curve),type,true);
                    continue;
                }
                bool coil=type==Shape.Box;
                if(coil) BoxCoil(h,w);
                else Fold(new Rect(-w/2,0,w,h),Mathf.FloorToInt(h/1.12f),Shape.Switchback);
                var panel=runs.Last();
                var origin=panel[0];
                for(int j=0;j<panel.Count;j++)
                {
                    var p=panel[j];
                    float along=coil?p.x-origin.x:p.y-origin.y+.42f;
                    float across=coil?p.y:p.x;
                    panel[j]=band.end+band.axis*along+Vector2.right*(mirror*across);
                }

                Split(FitRegion(panel),coil?Shape.Box:Shape.Switchback,true);
                continue;
            }
            float gap=0;
            float sign=random.Next(2)==0?1:-1;
            bool wide=shape==Shape.Curl || shape==Shape.Elbows || shape==Shape.Zigzag;
            if(!wide && random.Next(10)<(variant==0 ? 2 : 4))
            {
                shape=new[]{Shape.Curl,Shape.Zigzag,Shape.Elbows}[random.Next(3)];
                wide=true;
            }
            int lanes=wide?1:2;
            for(int lane=0;lane<lanes;lane++)
            {
                var points=new List<Vector2>();
                var pattern=shape switch {
                    Shape.Curl=>new[]{0,32,64,82,50,18},
                    Shape.Wave=>new[]{0,17,34,34,17},
                    Shape.Shoulder=>new[]{0,15,30,32,17,2},
                    Shape.Zigzag=>new[]{0,32,64,64,32},
                    Shape.Elbows=>new[]{0,33,66,85,52,19},
                    Shape.DoubleArch=>new[]{0,18,36,18,0,0},
                    Shape.Dip=>new[]{0,19,38,19,0},
                    _=>new[]{0,18,36,18}
                };
                if(lane==0 && free>=lanes) { gap=.9f; free-=lanes; }
                var pos=band.end+band.axis*gap;
                // Offset adjacent bends instead of tracing the same wave twice.
                int lead=!wide && lane==1 && variant!=0 ? random.Next(2,5) : 0;
                float amplitude=wide || variant==0 ? 1f : lane==0 ? .94f : .72f;
                int pause=wide ? 0 : variant%3;
                // Finish a full wave at a neutral tangent before switching to a broader arc.
                int join=2*(pattern.Length+pause);
                bool hybrid=variant!=0 && !wide && band.height-gap>(join+6)*spacing;
                if(hybrid) hybrids++;
                points.Add(pos);
                for(int j=0;Vector2.Dot(pos-band.end,band.axis)<band.height-.24f;j++)
                {
                    if(hybrid && j==join+lead)
                    {
                        pattern=new[]{0,0,18,36,51,36,18,0};
                        pause=0;
                    }
                    int localStep=Mathf.Max(0,j-lead);
                    if(hybrid && localStep>=join) localStep-=join;
                    int period=pattern.Length+pause;
                    int step=localStep%period;
                    float angle=step<pattern.Length
                        ? pattern[step]*amplitude*(localStep/period%2==0?1:-1)*Mathf.Deg2Rad : 0;
                    pos+=spacing*(band.axis*Mathf.Cos(angle)+Vector2.right*Mathf.Sin(angle)*sign);
                    points.Add(pos);
                }
                float shift=band.end.x+(wide?0:(lane==0?-.48f:.48f))-(points.Max(p=>p.x)+points.Min(p=>p.x))*.5f;
                for(int j=0;j<points.Count;j++) points[j]+=Vector2.right*shift;
                Split(FitRegion(points),shape,wide);
            }
        }
        // Prefer cuts where the final domino faces the next section.
        void Split(List<Vector2> points,Shape shape,bool wide,int minimumParts=1)
        {
            int parts=Mathf.Clamp(Mathf.RoundToInt(points.Count/Mathf.Lerp(TargetStarts>9?LineLimit:TargetStarts>7?43:27,8,progress)),1,Mathf.Min(4,points.Count/8));
            if(minimumParts>1)
                parts=Mathf.Max(minimumParts,Mathf.CeilToInt((float)points.Count/(LineLimit-2)));
            if(!shapes.Contains(shape)) shapes.Add(shape);
            int start=0;
            for(int k=1;k<=parts;k++)
            {
                int end=points.Count*k/parts;
                if((wide || minimumParts>1) && k<parts)
                {
                    if(minimumParts>1 && variant!=0)
                        end=Mathf.Clamp(end+random.Next(-4,5),start+7,points.Count-8*(parts-k));
                    int best=end;
                    float score=float.MaxValue;
                    for(int j=Mathf.Max(start+7,points.Count-(parts-k)*(LineLimit+1));j<=Mathf.Min(start+LineLimit,points.Count-8*(parts-k));j++)
                    {
                        float cost=Mathf.Abs(j-end)*.08f+Vector2.Angle(points[j+2]-points[j+1],points[j+1]-points[j-1]);
                        if(cost<score) {score=cost;best=j;}
                    }
                    end=best;
                }
                var section=points.GetRange(start,end-start);
                section.Reverse();
                var forward=(section[1]-section[2]).normalized;
                var initial=(section[0]-section[1]).normalized;
                section[0]=section[1]+spacing*(initial+forward).normalized;
                if(wide && k>1)
                {
                    var last=section.Count-1;
                    var aim=(Chains.Last()[0]-section[last-1]).normalized;
                    var before=(section[last-1]-section[last-2]).normalized;
                    float angle=Vector2.SignedAngle(before,aim)*Mathf.Deg2Rad;
                    angle=Mathf.Clamp(angle,-.61f,.61f);
                    section[last]=section[last-1]+spacing*(before*Mathf.Cos(angle)+new Vector2(-before.y,before.x)*Mathf.Sin(angle));
                }
                Chains.Add(section);
                groups.Add(shapes.IndexOf(shape));
                start=end+1;
            }
        }
        foreach(var path in Chains)
        for(int i=0;i<path.Count;i++)
        {
            var p=path[i];
            if(mirrorLayout) p.x=-p.x;
            if(flipLayout) p.y=-p.y;
            path[i]=rotate ? new Vector2(p.y,p.x) : p;
        }
    }

    // Paired tracks give the following strip two independent blockers.
    bool BuildJunctions(Vector2 size)
    {
        int layers=random.Next(4,7);
        var widths=Enumerable.Repeat(1,layers).ToArray();
        int pairs=MinimumMulti+random.Next(2);
        foreach(int j in Enumerable.Range(0,layers-1).OrderBy(i=>random.Next()).Take(pairs)) widths[j]=2;
        var openings=new HashSet<int>();
        int gaps=Mathf.RoundToInt(Mathf.Lerp(4,0,challenge)+random.Next(-1,2));
        foreach(int j in Enumerable.Range(1,layers-1).OrderBy(i=>random.Next()).Take(gaps))
            openings.Add(j);
        var bounds=new Rect(-size.x/2,-size.y/2,size.x,size.y);
        var inset=new float[4];
        var bundle=new int[4];
        int edge=random.Next(4);
        var designs=new[]{Shape.Chevron,Shape.Wave,Shape.Straight,Shape.DoubleArch,
            Shape.Swerve,Shape.Ripple,Shape.Shoulder,Shape.Zigzag,Shape.Dip}
            .OrderBy(s=>random.Next()).ToArray();
        int designIndex=0;
        int lastFar=-1;
        int turn=random.Next(2)==0?1:3;
        for(int k=0;k<layers;k++)
        {
            int previous=edge;
            if(openings.Contains(k-1)) edge=lastFar;
            else if(k>0) edge=(edge+(k==1 ? turn : random.Next(2)==0?1:3))%4;
            bool horizontal=edge%2==0;
            int near=horizontal?3:0, far=horizontal?1:2;
            if(previous==far || (k==0 && random.Next(2)==0)) (near,far)=(far,near);
            lastFar=far;
            float length=horizontal?bounds.width:bounds.height;
            int lanes=widths[k];
            const float pitch=.57f;
            float fromEdge=k==0?.50f:.54f;
            float thickness=fromEdge+(lanes==2 ? pitch+.37f : .54f);
            float stop=k==0?.24f:(bundle[near]==2?.51f:.68f)-inset[near];
            if(stop<.04f) return false;
            float end=length-(bundle[far]>0?.15f:.24f);
            var direction=horizontal?Vector2.right:Vector2.up;
            if(near==1 || near==2) direction=-direction;
            var normal=edge==0?Vector2.up:edge==1?Vector2.left:edge==2?Vector2.down:Vector2.right;
            var origin=bounds.center-direction*length/2-normal*(horizontal?bounds.height:bounds.width)/2;
            float phase=random.Next(2)==0 ? 1 : -1;
            for(int lane=0;lane<lanes;lane++)
            {
                var style=designs[designIndex++%designs.Length];
                if(!shapes.Contains(style)) shapes.Add(style);
                int group=shapes.IndexOf(style);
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
                            Shape.Ripple=>Mathf.Sin(t*6*Mathf.PI),
                            Shape.Dip=>Mathf.Sin(t*3*Mathf.PI),
                            Shape.Shoulder=>Mathf.Sin(t*Mathf.PI)*Mathf.Sin(t*2*Mathf.PI),
                            Shape.Zigzag=>2*Mathf.PingPong(5*t,1)-1,
                            Shape.Arch=>Mathf.Sin(t*Mathf.PI),
                            Shape.Wave=>Mathf.Sin(t*4*Mathf.PI),
                            Shape.DoubleArch=>Mathf.Pow(Mathf.Sin(t*2*Mathf.PI),2),
                            Shape.Chevron=>1-2*Mathf.Abs(2*t-1),
                            Shape.Swerve=>1-2*Mathf.SmoothStep(0,1,(t-.32f)/.36f),
                            _=>0
                        };
                        float taper=Mathf.SmoothStep(0,1,(Mathf.Min(u,length-u)-1.3f)/1.7f);
                        path.Add(anchor+direction*u+normal*(taper*(lanes==2 ? (lane==0?-.115f:.115f)+phase*bend*.15f : phase*bend*.44f)));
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
                    AddSections(sampled,group,k>=layers-2);

                }
                float exitPoint=openings.Contains(k) && (lane==0 || challenge<.5f) ? 1.34f : stop;
                float farStop=length-(bundle[far]==2?.51f:.68f)+inset[far];
                if(bundle[far]>0 && length>spacing*(LineLimit-1) && random.Next(4)!=0)
                {
                    // Start back to back, so the two halves depend on different neighbours.
                    float middle=Mathf.Lerp(exitPoint,farStop,.44f+.12f*(float)random.NextDouble());
                    Track(exitPoint,middle-.28f);
                    Track(farStop,middle+.28f);
                }
                else Track(exitPoint,end);
            }
            if(edge==0) bounds.yMin+=thickness;
            if(edge==1) bounds.xMax-=thickness;
            if(edge==2) bounds.yMax-=thickness;
            if(edge==3) bounds.xMin+=thickness;
            inset[edge]=thickness-fromEdge-(lanes-1)*pitch;
            bundle[edge]=lanes;
        }
        if(Mathf.Min(bounds.width,bounds.height)<4) return false;

        // Divide the remaining area along its longer axis, varying the seams.
        var areas=new List<Rect>{bounds};
        int regions=Mathf.Clamp(Mathf.RoundToInt(bounds.width*bounds.height/random.Next(28,36)),1,4);
        while(areas.Count<regions)
        {
            int index=0;
            for(int j=1;j<areas.Count;j++)
                if(areas[j].width*areas[j].height>areas[index].width*areas[index].height) index=j;
            Rect a=areas[index], b=a;
            float fraction=.42f+.16f*(float)random.NextDouble();
            if(Mathf.Max(a.width,a.height)<8f) break;
            if(a.width>a.height || (a.width>=8f && random.Next(3)==0))
            {
                a.xMax=a.xMin+a.width*fraction;
                b.xMin=a.xMax;
            }
            else
            {
                a.yMax=a.yMin+a.height*fraction;
                b.yMin=a.yMax;
            }
            areas[index]=a;
            areas.Add(b);
        }
        foreach(var area in areas)
            if(!AddMotif(area)) return false;
        return true;
    }

    bool AddMotif(Rect bounds)
    {
        bool swap=bounds.height>bounds.width;
        float w=swap?bounds.height:bounds.width, h=swap?bounds.width:bounds.height;
        int rows=Mathf.RoundToInt(h/1.09f);
        var motifs=new[]{Shape.Horseshoe,Shape.Elbows,Shape.Switchback,Shape.Box,Shape.Circle,Shape.Spiral,Shape.HalfCircle,Shape.Oval};
        var choices=Enumerable.Range(0,h>=4.2f ? motifs.Length : 4)
            .Where(i=>((i!=4 && i!=5) || w/h<1.3f) && (i!=7 || w/h>=1.18f))
            .Where(i=>!shapes.Contains(motifs[i]) && (i!=0 || !shapes.Contains(Shape.Arch))).ToArray();
        if(choices.Length==0 || h<3.4f) return false;
        int motif=choices[random.Next(choices.Length)];
        if(motif==0 || motif==1)
        {
            shapes.Add(motif==0 ? Shape.Horseshoe : Shape.Elbows);
            if(motif==0) Horseshoe(h,w); else Elbows(h,w);
            var path=runs.Last();
            path.Reverse();
            for(int j=0;j<path.Count;j++) path[j]=new Vector2(path[j].y,path[j].x);
        }
        else if(motif>=4)
        {
            shapes.Add(motifs[motif]);
            RoundPath(w,h,motifs[motif]);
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
            runs.Last().Reverse();
        }
        var core=runs.Last();
        float sign=random.Next(2)==0?1:-1;
        float flip=random.Next(2)==0?1:-1;
        for(int i=0;i<core.Count;i++)
        {
            var p=new Vector2(core[i].x*sign,core[i].y*flip);
            core[i]=bounds.center+(swap?new Vector2(p.y,p.x):p);
        }
        if(core.Count<9 || core.Count>LineLimit*6) return false;
        AddSections(core,shapes.Count-1,true);
        return true;
    }

    void AddSections(List<Vector2> path,int group,bool inner)
    {
        // Shorten inner tracks first to keep the outer dependency paths shallow.
        int sectionSize=inner ? Mathf.RoundToInt(Mathf.Lerp(57,23,challenge)) : LineLimit-1;
        int parts=Mathf.CeilToInt((float)path.Count/sectionSize);
        if(inner) parts=Mathf.Min(parts,6);
        int start=0;
        for(int i=1;i<=parts;i++)
        {
            int end=path.Count*i/parts;
            if(i<parts)
            {
                int best=end;
                float score=float.MaxValue;
                int lo=Mathf.Max(Mathf.Max(start+6,end-9),path.Count-(parts-i)*(LineLimit+1));
                int hi=Mathf.Min(start+LineLimit,end+9,path.Count-7*(parts-i));
                for(int j=lo;j<=hi;j++)
                {
                    float turn=Vector2.Angle(path[j+2]-path[j+1],path[j+3]-path[j+2]);
                    float cost=Mathf.Abs(j-end)+Mathf.Max(0,turn-FirstTurnLimit)*10f;
                    if(cost<score) {best=j; score=cost;}
                }
                end=best;
            }
            Chains.Add(path.GetRange(start,end-start));
            groups.Add(group);
            start=end+1;
        }
    }
}
