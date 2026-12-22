using System.Collections.Generic;
using System.Linq;
using UnityEngine;

// Geometry is planned before any GameObjects are built. All distances are board-local.
internal sealed class CampaignLayout
{
    enum Pattern { Spiral, Wave, Chevron, Racetrack, Switchback, Comb, Split, Arch, Circle, Swerve }
    // Tested at 0.285–0.315 unit intervals with the campaign tile.
    // The first hit has less momentum than a hit after a straight approach.
    const float FirstTurnLimit = 22f;
    const float RunningTurnLimit = 36f;
    readonly System.Random random;
    readonly float spacing;
    readonly List<List<Vector2>> runs = new();
    public readonly List<List<Vector2>> Chains = new();
    public readonly int Starters, Blocked;
    public readonly string Theme;
    public readonly int Family;
    public readonly float Coverage;

    public CampaignLayout(int level, int seed, int campaignLength, int attempt,
        Vector2 size, float spacing, float cell, int radius, Queue<int> recent = null)
    {
        this.spacing = spacing;
        random = new System.Random(unchecked(seed + level * 7919 + attempt * 104729));
        Starters = level <= 6 ? 4 : level <= 14 ? 3 : 2;
        // Add one or two required unlocks per board, then ease towards the physical capacity.
        float late = Mathf.Sqrt(Mathf.InverseLerp(26, Mathf.Max(27, campaignLength), level));
        Blocked = level <= 3 ? level + 1 : level <= 20
            ? 4 + Mathf.RoundToInt((level - 3) * 1.5f)
            : level <= 26 ? level + 10 : 36 + Mathf.RoundToInt(26 * late);

        // Each seed picks a boundary theme to separate adjacent shuffled cycles.
        int cycle = System.Enum.GetValues(typeof(Pattern)).Length;
        var shuffle = new System.Random(unchecked(seed + (level - 1) / cycle * 193));
        int boundary = new System.Random(seed).Next(cycle);
        var order = Enumerable.Range(0, cycle).Where(i => i != boundary)
            .OrderBy(i => shuffle.Next()).ToList();
        order.Insert(0, boundary);
        if (recent != null)
        {
            // Prefer unseen families; retry older ones before the most recent ones.
            var history=recent.ToList();
            order=order.OrderBy(i => history.LastIndexOf(i)).ToList();
        }
        int slot = recent == null ? (level - 1) % cycle : 0;
        var pattern = (Pattern)order[slot];
        if (level <= 3 && pattern == Pattern.Comb) pattern = Pattern.Arch;
        // Explore other families before using the low-curvature fallback.
        if (attempt >= 12) pattern = (Pattern)order[(slot + 1 + (attempt-12)/4) % cycle];
        bool fallback = attempt >= 32;
        if (fallback) pattern = attempt % 2 == 0 ? Pattern.Racetrack : Pattern.Switchback;
        Family = (int)pattern;

        // Alternate the dominant axis across a campaign, independent of retry count.
        bool vertical = ((seed ^ level) & 1) == 0;
        bool polar = pattern == Pattern.Circle || pattern == Pattern.Spiral;
        if (polar) vertical = size.y > size.x;
        if (fallback) vertical = attempt % 4 < 2;
        float width = vertical ? size.y : size.x;
        float height = vertical ? size.x : size.y;
        var board = new Rect(-width/2, -height/2, width, height);
        bool divideAcross = !fallback && pattern!=Pattern.Swerve && (random.Next(3) == 0 || pattern == Pattern.Split ||
            pattern == Pattern.Racetrack || pattern == Pattern.Spiral || pattern == Pattern.Comb);
        var regions = new List<Rect>();
        if (polar)
        {
            float side = height * (Starters == 4 ? .74f : 1f);
            bool first = random.Next(2)==0;
            var square = new Rect(first ? board.xMin : board.xMax-side,board.yMin,side,side);
            regions.Add(square);
            if (side < height) regions.Add(new Rect(square.x,square.yMax,side,height-side));
            Bands(regions,new Rect(first ? square.xMax : board.xMin,board.yMin,width-side,height),
                Starters-regions.Count);
        }
        else if (Starters==2 && divideAcross && pattern!=Pattern.Swerve)
        {
            float cut=width*random.Next(33,68)/100f;
            regions.Add(new Rect(board.x,board.y,cut,height));
            regions.Add(new Rect(board.x+cut,board.y,width-cut,height));
        }
        else if (divideAcross && Starters >= 3)
        {
            float cut = width * random.Next(43,58) / 100f;
            Bands(regions, new Rect(board.x, board.y, cut, height), Starters/2);
            Bands(regions, new Rect(board.x+cut, board.y, width-cut, height), (Starters+1)/2);
        }
        else Bands(regions, board, Starters);

        var motifs = new List<Pattern>();
        float phase = random.Next(2) == 0 ? -1 : 1;
        // Ease the distortion on retries to keep hairpins within physical reach.
        phase *= Mathf.Pow(.87f, attempt % 4);
        foreach (var area in regions)
        {
            var shape = pattern;
            if (!fallback && (pattern == Pattern.Split || motifs.Count == 1 ||
                (motifs.Count > 1 && random.Next(3) == 0)))
            {
                do shape = random.Next(6) == 5 ? Pattern.Arch : (Pattern)random.Next(5);
                while (motifs.Count == 1 && shape == motifs[0]);
            }
            if (!polar && shape==Pattern.Spiral)
                shape=motifs.Contains(Pattern.Racetrack) ? Pattern.Arch : Pattern.Racetrack;
            if (polar && motifs.Count>0) shape = random.Next(2)==0 ? Pattern.Arch : Pattern.Switchback;
            if (pattern==Pattern.Swerve) shape=Pattern.Swerve;
            if (shape == Pattern.Comb && motifs.Count > 0) shape = Pattern.Chevron;

            bool rotate = area.height > area.width;
            if ((divideAcross || pattern == Pattern.Switchback && !fallback) &&
                motifs.Count % 2 == 1 && shape != Pattern.Spiral && shape != Pattern.Racetrack)
                rotate = !rotate;
            float w = rotate ? area.height : area.width;
            float h = rotate ? area.width : area.height;
            int lanes = Mathf.Max(2, Mathf.RoundToInt(h / 1.10f));
            var local = new Rect(-w/2,-h/2,w,h);
            int begin = runs.Count;
            if (polar && motifs.Count==0) RoundPath(w,pattern==Pattern.Circle);
            else if (shape == Pattern.Comb) Comb(local, lanes);
            else if (shape == Pattern.Racetrack)
                Coil(local, lanes, shape == Pattern.Racetrack, attempt < 4 ? .37f : .22f);
            else Fold(local, lanes, shape);
            motifs.Add(shape);

            bool flip = random.Next(2) == 1;
            bool invert = random.Next(2) == 1;
            for (int k = begin; k < runs.Count; k++)
            for (int j = 0; j < runs[k].Count; j++)
            {
                Vector2 point = runs[k][j];
                if (flip) point.x = -point.x;
                if (invert) point.y = -point.y;
                point = area.center + (rotate ? new Vector2(point.y, point.x) : point);
                // Warp neighboring tracks together so the silhouette can cross region boundaries.
                float t = point.x / width;
                float envelope = Mathf.Cos(Mathf.PI * point.y / height);
                // Keep the outside hairpins round when neighboring lanes are warped.
                envelope *= Mathf.SmoothStep(0,1,(width/2 - Mathf.Abs(point.x) - 1.1f) / 3f);
                if (pattern == Pattern.Chevron)
                    point.y += phase * envelope * 2.3f * (1 - 2*Mathf.Sqrt(4*t*t + .004f));
                if (pattern == Pattern.Arch)
                    point.y += phase * envelope * 2.1f * Mathf.Cos(2*Mathf.PI*t);
                if (pattern == Pattern.Swerve)
                    point.y += phase * envelope * 1.85f * (float)System.Math.Tanh(7*t);
                if (pattern == Pattern.Wave)
                    point.y += phase * envelope * 1.65f * Mathf.Sin(2*Mathf.PI*t);
                runs[k][j] = vertical ? new Vector2(point.y, point.x) : point;
            }
        }
        if (pattern == Pattern.Chevron || pattern == Pattern.Arch || pattern == Pattern.Wave || pattern == Pattern.Swerve)
        {
            var warped = runs.ToArray();
            runs.Clear();
            foreach (var path in warped) AddRun(path);
        }
        Theme = string.Join(" + ", motifs.Distinct());

        if (!SplitRuns()) return;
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
        int columns = Mathf.CeilToInt(size.x / cell);
        int rowsTotal = Mathf.CeilToInt(size.y / cell);
        var covered = new bool[columns, rowsTotal];
        int filled = 0;
        foreach (var chain in Chains)
        foreach (var point in chain)
        {
            int x = Mathf.FloorToInt((point.x + size.x / 2) / cell);
            int y = Mathf.FloorToInt((point.y + size.y / 2) / cell);
            for (int a = Mathf.Max(0,x-radius); a <= Mathf.Min(columns-1,x+radius); a++)
            for (int b = Mathf.Max(0,y-radius); b <= Mathf.Min(rowsTotal-1,y+radius); b++)
            {
                if (covered[a,b]) continue;
                covered[a,b] = true;
                filled++;
            }
        }
        Coverage = (float)filled / (columns * rowsTotal);
    }

    void Bands(List<Rect> regions, Rect area, int count)
    {
        float pitch = area.height / Mathf.RoundToInt(area.height / 1.10f);
        for (int i = count; i > 0; i--)
        {
            int lanes = Mathf.RoundToInt(area.height / (i * pitch));
            if (i > 1 && lanes >= 5) lanes += random.Next(-1,2);
            float h = i == 1 ? area.height : lanes * pitch;
            regions.Add(new Rect(area.x, area.y, area.width, h));
            area.yMin += h;
        }
    }

    void Comb(Rect area, int lanes)
    {
        float step = area.height / lanes;
        float edge = area.xMax - .58f;
        AddRun(new List<Vector2> { new(edge, area.yMin + .5f), new(edge, area.yMax - .5f) });
        for (int i = 0; i < lanes; i++)
        {
            float y = area.yMin + (i + .5f) * step;
            AddRun(new List<Vector2> { new(area.xMin + .58f,y), new(edge - .68f,y) });
        }
    }

    void Fold(Rect area, int lanes, Pattern shape)
    {
        var path = new List<Vector2>();
        float step = area.height / lanes;
        float radius = step / 2;
        float half = area.width / 2 - .55f - radius;
        float amplitude = .28f + .23f * (float)random.NextDouble();
        int waves = random.Next(1, 3);
        for (int i = 0; i < lanes; i++)
        {
            float y = area.yMin + (i + .5f) * step;
            int sign = i % 2 == 0 ? 1 : -1;
            for (int j = 0; j <= 120; j++)
            {
                float t = sign > 0 ? j / 120f : 1 - j / 120f;
                float bend = shape switch {
                    Pattern.Wave => Mathf.Sin(2 * waves * Mathf.PI * t),
                    Pattern.Chevron => 1 - Mathf.Sqrt(4 * (t-.5f) * (t-.5f) + .005f),
                    Pattern.Arch => Mathf.Sin(Mathf.PI * t),
                    _ => 0
                };
                float taper = Mathf.Sin(Mathf.PI * (i+.5f) / lanes);
                // Enter each return bend tangentially rather than sharply reversing the slope.
                float edge = Mathf.Min(t, 1-t) * 2 * half;
                float offset = amplitude * bend * taper * Mathf.SmoothStep(0,1,edge / 1.6f);
                path.Add(new Vector2((2*t-1)*half, y + offset));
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
        int turns=Mathf.Max(3,Mathf.RoundToInt(outer-.85f)+(rings?0:1));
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

    void Coil(Rect area, int lanes, bool round, float curvature)
    {
        float step = area.height / lanes;
        float left = area.xMin + .56f, right = area.xMax - .56f;
        float bottom = area.yMin + step/2, top = area.yMax - step/2;
        var corners = new List<Vector2>();
        while (bottom <= top + .01f && left < right)
        {
            corners.Add(new Vector2(left,bottom));
            corners.Add(new Vector2(right,bottom));
            if (top - bottom < .5f) break;
            corners.Add(new Vector2(right,top));
            corners.Add(new Vector2(left,top));
            bottom += step;
            top -= step;
            left += step;
            right -= step;
            if (bottom <= top + .01f) corners.Add(new Vector2(left-step,bottom));
        }
        var path = new List<Vector2> { corners[0] };
        for (int i = 1; i < corners.Count-1; i++)
        {
            var a = corners[i];
            var u = a - corners[i-1];
            var v = corners[i+1] - a;
            if (Vector2.Dot(u.normalized,v.normalized) > .99f) continue;
            float r = Mathf.Min(round ? 1.45f : .55f, Mathf.Min(u.magnitude,v.magnitude)*.5f);
            var center = a - r*u.normalized + r*v.normalized;
            for (int j = 0; j <= 20; j++)
            {
                float angle = j * Mathf.PI / 40;
                path.Add(center + r*(Mathf.Sin(angle)*u.normalized - Mathf.Cos(angle)*v.normalized));
            }
        }
        path.Add(corners[corners.Count-1]);
        if (round)
        {
            // Bend the nested turns into ovals, retaining part of the square outer rim.
            for (int i = 0; i < path.Count; i++)
            {
                var p = path[i];
                float x = 2 * p.x / area.width, y = 2 * p.y / area.height;
                path[i] = new Vector2(p.x * Mathf.Sqrt(1-curvature*y*y), p.y * Mathf.Sqrt(1-curvature*x*x));
            }
        }
        path.Reverse();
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

    bool SplitRuns()
    {
        // Cut at a reachable distance, so a dependency exists only if the physical sweep agrees.
        int[] parts = Enumerable.Repeat(1, runs.Count).ToArray();
        for (int i = runs.Count; i < Blocked + Starters; i++)
        {
            int best = -1;
            double highest = 0;
            for (int j = 0; j < runs.Count; j++)
            {
                if (runs[j].Count < (parts[j]+1)*9) continue;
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
                start = end+1;
            }
        }
        return Chains.Count == Blocked + Starters;
    }
}

