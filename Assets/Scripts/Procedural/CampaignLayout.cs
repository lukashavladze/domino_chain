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
            float score=2*parallel+4*clusters+6*Mathf.Max(0,Share(Dominant)-.27f)
                +8*Mathf.Max(0,Share(Shape.Straight)-.15f)
                +7*Mathf.Max(0,Share(Shape.Swerve)+Share(Shape.Horseshoe)+Share(Shape.Arch)-.25f)
                -.12f*(shares.Count-MinimumShapes);
            foreach(var curve in new[]{Shape.Circle,Shape.HalfCircle,Shape.Oval,Shape.Spiral})
                if(Share(curve)>0 && (history==null || history.Count==0 ||
                    history.Count(old=>old.Share(curve)>0)<.45f*history.Count)) score-=.3f;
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
                        +1.5f*Mathf.Max(0,RouteOverlap(old)-.55f);
            }
            foreach(var shape in shares.Keys)
                if(!history.Any(old=>old.Share(shape)>0)) score-=.25f;
            return score+worst+10*Mathf.Max(0,worst-.65f);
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
    readonly float challenge;
    const float ShapeLimit=.35f;
    public readonly string Theme;

    public float Coverage { get; private set; }
    public bool IsStraight(int chain) => shapes[groups[chain]]==Shape.Straight;

    public CampaignLayout(int level, int seed, int campaignLength, int attempt,
        Vector2 size, float spacing, float cell, int radius)
    {
        this.spacing = spacing;
        random = new System.Random(unchecked(seed + level * 7919 + attempt * 104729));
        float progress=Mathf.InverseLerp(1,200,level);
        float late=Mathf.InverseLerp(200,Mathf.Max(201,campaignLength),level);
        challenge=.8f*progress+.2f*late;
        TargetStarts=Mathf.RoundToInt(Mathf.Lerp(9,5,challenge));
        DepthLimit=Mathf.RoundToInt(Mathf.Lerp(5,8,Mathf.Min(1,challenge*1.25f)));
        LineLimit=Mathf.RoundToInt(Mathf.Lerp(58,38,Mathf.Min(1,challenge*1.15f)));
        MinimumBlocked=Mathf.RoundToInt(Mathf.Lerp(5,37,challenge));
        MinimumMulti=Mathf.RoundToInt(Mathf.Lerp(1,3.4f,challenge));
        MinimumBranches=Mathf.RoundToInt(Mathf.Lerp(1,3,challenge));
        const int branchStart=120;
        float density=Mathf.InverseLerp(branchStart,Mathf.Max(branchStart+1,campaignLength),level);
        branching=level>=branchStart || attempt>=100;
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
            BuildBranches(size,density,attempt%4,attempt%8);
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
        Theme = string.Join(" + ", shapes);
        foreach (var chain in Chains)
        {
            if(chain.Count>LineLimit || chain.Count<(branching ? 7 : 10)) return;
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
        int similarArea=0;
        foreach(int mask in covered)
            if((mask&similarMask)!=0) similarArea++;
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
        var motifs=new[]{Shape.Curl,Shape.Wave,Shape.Shoulder,Shape.Zigzag,Shape.Elbows,
            Shape.DoubleArch,Shape.Ripple,Shape.Dip};
        var bands=new List<(Vector2 end,Vector2 axis,float width,float height,float leftBend,float rightBend,bool isPanel)>();
        int panels=TargetStarts>=5 ? 3 : 2;
        if(variant==1 && TargetStarts>=6) panels=4;
        var panelOrder=Enumerable.Range(0,4).OrderBy(x=>random.Next()).Take(panels).ToArray();
        int quadrant=0;
        void Region(float left,float right,float y,int direction)
        {
            float width=right-left;
            int count=Mathf.Max(2,Mathf.RoundToInt(width/2.20f));
            float pitch=width/count;
            // Alternate edge clusters, interior islands and freely placed panels.
            int spanCount=variant==2 && count>=3 && half-direction*y>5.3f ? 3 : 2;
            int panel=-1;
            if(panelOrder.Contains(quadrant++))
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
                float inset=fork && direction>0 && Mathf.Abs(x-center)<capWidth+span*.5f+.28f ? .69f : 0;
                bands.Add((new Vector2(x,y+direction*.58f),Vector2.up*direction,
                    span,half-inset-.58f-direction*y,leftBend,rightBend,panel>=0 && boundary==panel+spanCount));
                previous=next;
                leftBend=rightBend;
            }
        }
        Region(-edge+.38f,center-.95f,upper,1);
        Region(rim+.52f,center-.95f,upper,-1);
        Region(center+.54f,edge+.25f,lower,1);
        Region(center-.65f,edge+.25f,lower,-1);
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
                if(band.leftBend==0 && band.rightBend==0) return path;
                for(int j=0;j<path.Count;j++)
                {
                    var offset=path[j]-band.end;
                    float t=Mathf.Clamp01(Vector2.Dot(offset,band.axis)/band.height);
                    float bend=Mathf.Lerp(band.leftBend,band.rightBend,.5f+offset.x/band.width);
                    path[j]+=Vector2.right*(bend*4*t*(1-t));
                }
                // Restore tile spacing before line splitting and all normal physics checks.
                AddRun(path);
                return runs.Last();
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
                if(type==Shape.Spiral && ratio>1.36f) type=Shape.Oval;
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
            int parts=Mathf.Clamp(Mathf.RoundToInt(points.Count/Mathf.Lerp(TargetStarts>7?43:27,8,progress)),1,Mathf.Min(4,points.Count/8));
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
