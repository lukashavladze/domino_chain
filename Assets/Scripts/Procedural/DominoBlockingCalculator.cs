using System.Collections.Generic;
using UnityEngine;

public class DominoBlockingCalculator : MonoBehaviour
{
    [Header("Blocking Detection")]

    [Tooltip("Extra space around the simulated fallen domino.")]
    [Range(0f, 0.1f)]
    public float padding = 0.01f;

    [Range(0.5f, 1.1f)]
    public float fallReachMultiplier = 0.90f;

    [Range(0.01f, 0.25f)]
    public float landingTolerance = 0.08f;

    [Range(0.1f, 1.0f)]
    public float widthMultiplier = 0.45f;
    [Header("Whole-Line Fall Sweep")]

    [Min(4)]
    public int fallSweepSamples = 16;

    [Min(0f)]
    public float fallSweepPadding = 0.01f;

    [Min(1f)]
    public float fallDistanceMultiplier = 1.1f;

    [Header("Debug")]
    public bool logDependencies = false;




    // Horizontal projection of a standing box or its full 0..90 degree sweep.
    // Along the pivot axis the extent is constant. Along the fall direction
    // the outer corner traces an arc, bounded by its distance from the pivot.
    internal readonly struct Footprint
    {
        public readonly Vector2 center, forward, side;
        readonly float length, width;
        public Footprint(Vector2 c,Vector2 f,float l,float w)
        {
            center=c; forward=f; side=new Vector2(-f.y,f.x); length=l; width=w;
        }
        public float Radius(Vector2 axis) =>
            Mathf.Abs(Vector2.Dot(axis,forward))*length + Mathf.Abs(Vector2.Dot(axis,side))*width;
        // Placement only. Increase the minimum separation of two standing
        // footprints, including the existing lateral sweep clearance.
        public bool TooCloseForPlacement(Footprint other,float padding)
        {
            const float separationScale=1.10f;
            Vector2 d=(other.center-center)/separationScale;
            float margin=Mathf.Max(.025f,padding);
            return Mathf.Abs(Vector2.Dot(d,forward))<=length+other.Radius(forward)+margin &&
                   Mathf.Abs(Vector2.Dot(d,side))<=width+other.Radius(side)+margin &&
                   Mathf.Abs(Vector2.Dot(d,other.forward))<=other.length+Radius(other.forward)+margin &&
                   Mathf.Abs(Vector2.Dot(d,other.side))<=other.width+Radius(other.side)+margin;
        }
        public bool Touches(Footprint other)
        {
            Vector2 d=other.center-center;
            return Mathf.Abs(Vector2.Dot(d,forward))<=length+other.Radius(forward) &&
                   Mathf.Abs(Vector2.Dot(d,side))<=width+other.Radius(side) &&
                   Mathf.Abs(Vector2.Dot(d,other.forward))<=other.length+Radius(other.forward) &&
                   Mathf.Abs(Vector2.Dot(d,other.side))<=other.width+Radius(other.side);
        }
    }

    static Vector2 Flat(Vector3 p) => new Vector2(p.x,p.z);

    // Compute each envelope once. Only compare tiles whose sweeps can reach
    // one another, even when both lines are in motion.
    public readonly HashSet<DominoLine> tipBlocked = new();
    public readonly HashSet<(DominoLine,DominoLine)> sideHits = new();

    void RecordContact(Domino falling,Domino standing)
    {
        var line=falling.ownerLine;
        line.AddBlocker(standing.ownerLine);
        if(standing==standing.ownerLine.firstDomino)
        {
            if(falling==line.dominoes[line.dominoes.Count-1]) tipBlocked.Add(line);
        }
        else sideHits.Add((line,standing.ownerLine));
    }

    public bool BuildClearance(IList<DominoLine> lines,bool generate)
    {
        tipBlocked.Clear();
        sideHits.Clear();
        var tiles=new List<(Domino tile,Footprint standing,Footprint sweep)>();
        float limit=0;
        foreach(var line in lines)
        {
            if(!line || (!generate && !line.useGeneratedBlocking)) continue;
            line.ClearContacts();
            if(generate)
            {
                line.ClearGeneratedBlocking();
                line.useGeneratedBlocking=true;
            }
            var path=line.dominoes;
            for(int i=0;i<path.Count;i++)
            {
                var tile=path[i];
                var box=tile.GetComponentInChildren<BoxCollider>(true);
                if(!box || path.Count<2) return false;
                var tr=box.transform;
                var size=Vector3.Scale(box.size,tr.lossyScale);
                var center=Flat(tr.TransformPoint(box.center));
                var stand=new Footprint(center,Flat(tr.forward).normalized,
                    Mathf.Abs(size.z)/2,Mathf.Abs(size.x)/2);
                var direction=Flat(i+1<path.Count ? path[i+1].transform.position-tile.transform.position :
                    tile.transform.position-path[i-1].transform.position).normalized;
                var sweep=Sweep(stand,direction,size.y,ref limit);
                tiles.Add((tile,stand,sweep));
            }
        }
        return ScanContacts(tiles,limit,generate,null);
    }

    internal Footprint Sweep(Footprint stand,Vector2 direction,float height,ref float limit)
    {
        float back=stand.Radius(direction);
        float halfWidth=stand.Radius(new Vector2(-direction.y,direction.x));
        float reach=Mathf.Sqrt(height*height+back*back)*Mathf.Max(1,fallDistanceMultiplier);
        float margin=Mathf.Max(.025f,fallSweepPadding);
        var sweep=new Footprint(stand.center+direction*((reach-back)/2),direction,
            (reach+back)/2+margin,halfWidth+margin);
        limit=Mathf.Max(limit,reach+halfWidth+2*margin);
        return sweep;
    }

    // Reject unsuitable campaign layouts before instantiating hundreds of tiles.
    internal List<List<int>> PreviewContacts(List<List<Vector2>> paths,Vector3 size)
    {
        var tiles=new List<(Domino tile,Footprint standing,Footprint sweep)>();
        var graph=new List<List<int>>();
        var owners=new List<int>();
        float limit=0;
        for(int line=0;line<paths.Count;line++)
        {
            graph.Add(new List<int>());
            var path=paths[line];
            for(int i=0;i<path.Count;i++)
            {
                var tangent=(path[Mathf.Min(i+1,path.Count-1)]-path[Mathf.Max(i-1,0)]).normalized;
                var direction=(i+1<path.Count ? path[i+1]-path[i] : path[i]-path[i-1]).normalized;
                var stand=new Footprint(path[i],tangent,size.x/2,size.z/2);
                tiles.Add((null,stand,Sweep(stand,direction,size.y,ref limit)));
                owners.Add(line);
            }
        }
        return ScanContacts(tiles,limit,true,owners,graph) ? graph : null;
    }

    bool ScanContacts(List<(Domino tile,Footprint standing,Footprint sweep)> tiles,
        float limit,bool generate,List<int> owners,List<List<int>> graph=null)
    {
        var bins=new Dictionary<Vector2Int,List<int>>();
        for(int i=0;i<tiles.Count;i++)
        {
            var a=tiles[i];
            var key=Vector2Int.FloorToInt(a.standing.center/(2*limit));
            for(int x=-1;x<=1;x++)
            for(int y=-1;y<=1;y++)
            {
                if(!bins.TryGetValue(key+new Vector2Int(x,y),out var near)) continue;
                foreach(int j in near)
                {
                    var b=tiles[j];
                    if(graph!=null ? owners[i]==owners[j] : a.tile.ownerLine==b.tile.ownerLine) continue;
                    if(generate && a.standing.TooCloseForPlacement(b.standing,fallSweepPadding)) return false;
                    if(!a.sweep.Touches(b.sweep)) continue;
                    bool ab=a.sweep.Touches(b.standing), ba=b.sweep.Touches(a.standing);
                    if(graph!=null)
                    {
                        int first=owners[i], second=owners[j];
                        if(ab && ba) return false;
                        if(ab && !graph[first].Contains(second)) graph[first].Add(second);
                        if(ba && !graph[second].Contains(first)) graph[second].Add(first);
                        continue;
                    }
                    var left=a.tile.ownerLine;
                    var right=b.tile.ownerLine;
                    if(generate)
                    {
                        if(ab && ba) return false;
                        if(ab) RecordContact(a.tile,b.tile);
                        if(ba) RecordContact(b.tile,a.tile);
                    }
                    left.AddContact(b.tile,ab);
                    right.AddContact(a.tile,ba);
                }
            }
            if(!bins.TryGetValue(key,out var bucket)) bins[key]=bucket=new List<int>();
            bucket.Add(i);
        }
        return true;
    }

    public void CalculateBlocking(List<DominoLine> lines)
    {
        CalculateBlocking(lines, null);
    }

    // A generation attempt adds and removes lines without moving accepted dominoes.
    internal void CalculateBlocking(
        List<DominoLine> lines,
        Dictionary<(DominoLine Falling, DominoLine Standing), bool> cachedPairs)
    {
        if (lines == null)
            return;
        Physics.SyncTransforms();
        standingBounds.Clear();

        // ==========================================
        // CLEAR OLD DEPENDENCIES
        // ==========================================

        foreach (DominoLine line in lines)
        {
            if (line == null)
                continue;

            line.ClearGeneratedBlocking();
            line.useGeneratedBlocking = true;
        }

        // ==========================================
        // CHECK EACH LINE
        // ==========================================

        foreach (DominoLine targetLine in lines)
        {
            if (targetLine == null)
                continue;

            foreach (DominoLine otherLine in lines)
            {
                if (otherLine == null ||
                    otherLine == targetLine)
                {
                    continue;
                }

                // IMPORTANT:
                //
                // Simulate every domino in targetLine.
                // Any standing line intersecting its fall
                // sweep becomes a prerequisite.
                //
                // otherLine stays standing.

                var pair = (targetLine, otherLine);
                if (cachedPairs == null || !cachedPairs.TryGetValue(pair, out bool isBlocked))
                {
                    isBlocked = DoesAnyDominoPhysicallyHitLine(targetLine, otherLine);
                    if (cachedPairs != null)
                        cachedPairs.Add(pair, isBlocked);
                }

                if (isBlocked)
                {
                    targetLine.AddBlocker(
                        otherLine);

                    if (logDependencies)
                    {
                        Debug.Log(
                            targetLine.name +
                            " BLOCKED BY " +
                            otherLine.name);
                    }
                }
            }
        }
    }



    private bool IsStandingLineCloseEnough(
        Domino fallingDomino,
        DominoLine standingLine)
    {
        if (fallingDomino == null ||
            standingLine == null ||
            standingLine.dominoes == null)
            return false;

        BoxCollider fallingBox =
            fallingDomino.GetComponentInChildren<BoxCollider>();

        if (fallingBox == null)
            return true; // Let the existing collision logic decide.

        Vector3 scale = fallingBox.transform.lossyScale;

        Vector3 size = Vector3.Scale(
            fallingBox.size,
            new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)));

        float height = size.y;

        // Deliberately generous distance to avoid
        // rejecting real blockers.
        float searchRadius =
            height * (Mathf.Max(1f, fallDistanceMultiplier) + 2f)
            + Mathf.Max(size.x, size.z)
            + fallSweepPadding * 2f;

        Vector3 center =
            fallingBox.transform.TransformPoint(
                fallingBox.center);

        if (!standingBounds.TryGetValue(standingLine, out List<Bounds> bounds))
        {
            bounds = new List<Bounds>(standingLine.dominoes.Count);
            foreach (Domino other in standingLine.dominoes)
            {
                if (other == null)
                    continue;

                BoxCollider otherBox = other.GetComponentInChildren<BoxCollider>();
                if (otherBox == null)
                {
                    // Missing boxes still require an exact overlap query.
                    bounds = null;
                    break;
                }

                bounds.Add(otherBox.bounds);
            }
            standingBounds.Add(standingLine, bounds);
        }

        if (bounds == null)
            return true;

        float radiusSquared = searchRadius * searchRadius;
        foreach (Bounds boxBounds in bounds)
        {
            if (boxBounds.SqrDistance(center) <= radiusSquared)
                return true;
        }

        return false;
    }



    private readonly Collider[] sweepHits = new Collider[32];
    private readonly Dictionary<DominoLine, List<Bounds>> standingBounds = new();

    private bool DoesAnyDominoPhysicallyHitLine(
        DominoLine fallingLine,
        DominoLine standingLine)
    {
        if (fallingLine == null ||
            standingLine == null ||
            fallingLine == standingLine)
            return false;

        if (fallingLine.dominoes == null ||
            fallingLine.dominoes.Count < 2 ||
            standingLine.dominoes == null ||
            standingLine.dominoes.Count == 0)
            return false;

        for (int index = 0;
             index < fallingLine.dominoes.Count;
             index++)
        {
            Domino domino = fallingLine.dominoes[index];

            if (domino == null)
                continue;

            if (!IsStandingLineCloseEnough(
        domino,
        standingLine))
            {
                continue;
            }

            Vector3 direction;

            if (index < fallingLine.dominoes.Count - 1)
            {
                Domino next = fallingLine.dominoes[index + 1];

                if (next == null)
                    continue;

                direction =
                    next.transform.position -
                    domino.transform.position;
            }
            else
            {
                Domino previous = fallingLine.dominoes[index - 1];

                if (previous == null)
                    continue;

                direction =
                    domino.transform.position -
                    previous.transform.position;
            }

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                continue;

            direction.Normalize();

            BoxCollider box =
                domino.GetComponentInChildren<BoxCollider>();

            if (box == null)
                continue;

            Vector3 scale = box.transform.lossyScale;

            scale.x = Mathf.Abs(scale.x);
            scale.y = Mathf.Abs(scale.y);
            scale.z = Mathf.Abs(scale.z);

            Vector3 size =
                Vector3.Scale(box.size, scale);

            Vector3 halfExtents =
                size * 0.5f;

            halfExtents +=
                Vector3.one * fallSweepPadding;

            Vector3 standingCenter =
                box.transform.TransformPoint(box.center);

            Vector3 pivot =
                standingCenter -
                box.transform.up * (size.y * 0.5f);

            Vector3 rotationAxis =
                Vector3.Cross(Vector3.up, direction);

            if (rotationAxis.sqrMagnitude < 0.001f)
                continue;

            rotationAxis.Normalize();

            int samples = Mathf.Max(4, fallSweepSamples);

            for (int sample = 1;
                 sample <= samples;
                 sample++)
            {
                float t = sample / (float)samples;

                float angle =
                    Mathf.Lerp(5f, 90f, t);

                Quaternion deltaRotation =
                    Quaternion.AngleAxis(
                        angle,
                        rotationAxis);

                Vector3 center =
                    pivot +
                    deltaRotation *
                    (standingCenter - pivot);

                // Match the generator's extended fall reach.
                Vector3 fallOffset =
                    center - standingCenter;

                float forwardDistance =
                    Mathf.Max(
                        0f,
                        Vector3.Dot(
                            fallOffset,
                            direction));

                center += direction *
                    (forwardDistance *
                     (fallDistanceMultiplier - 1f));

                Quaternion rotation =
                    deltaRotation * box.transform.rotation;

                Collider[] hits = sweepHits;
                int hitCount = Physics.OverlapBoxNonAlloc(
                    center, halfExtents, hits, rotation, ~0, QueryTriggerInteraction.Ignore);
                if (hitCount == hits.Length)
                {
                    hits = Physics.OverlapBox(
                        center, halfExtents, rotation, ~0, QueryTriggerInteraction.Ignore);
                    hitCount = hits.Length;
                }

                for (int hitIndex = 0; hitIndex < hitCount; hitIndex++)
                {
                    Collider hit = hits[hitIndex];
                    Domino other =
                        hit.GetComponentInParent<Domino>();

                    if (other == null)
                        continue;

                    if (other == domino)
                        continue;

                    if (other.ownerLine != standingLine)
                        continue;

                    if (!other.IsStanding())
                        continue;

                    if (logDependencies)
                    {
                        Debug.Log(
                            $"WHOLE LINE BLOCK | " +
                            $"{fallingLine.name} | " +
                            $"Domino={index} | " +
                            $"BlockedBy={standingLine.name} | " +
                            $"Angle={angle:F1}");
                    }

                    return true;
                }
            }
        }

        return false;
    }




    private bool DoesAnyDominoHitLine(
        DominoLine fallingLine,
        DominoLine standingLine)
    {
        if (fallingLine == null ||
            standingLine == null ||
            fallingLine == standingLine)
            return false;

        if (fallingLine.dominoes == null ||
            fallingLine.dominoes.Count < 2 ||
            standingLine.dominoes == null ||
            standingLine.dominoes.Count == 0)
            return false;

        for (int i = 0; i < fallingLine.dominoes.Count; i++)
        {
            Domino current = fallingLine.dominoes[i];

            if (current == null)
                continue;

            Vector3 direction;

            if (i < fallingLine.dominoes.Count - 1)
            {
                Domino next = fallingLine.dominoes[i + 1];

                if (next == null)
                    continue;

                direction =
                    next.transform.position -
                    current.transform.position;
            }
            else
            {
                Domino previous = fallingLine.dominoes[i - 1];

                if (previous == null)
                    continue;

                direction =
                    current.transform.position -
                    previous.transform.position;
            }

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.0001f)
                continue;

            direction.Normalize();

            BoxCollider box =
                current.GetComponentInChildren<BoxCollider>();

            if (box == null)
                continue;

            Vector3 scaledSize = Vector3.Scale(
                box.size,
                box.transform.lossyScale);

            float height = Mathf.Abs(scaledSize.y);

            float reach =
                height * fallReachMultiplier;

            float dominoWidth = Mathf.Max(
                Mathf.Abs(scaledSize.x),
                Mathf.Abs(scaledSize.z));

            float lateralTolerance =
                dominoWidth * widthMultiplier;

            foreach (Domino other in standingLine.dominoes)
            {
                if (other == null)
                    continue;

                Vector3 toOther =
                    other.transform.position -
                    current.transform.position;

                toOther.y = 0f;

                float forwardDistance =
                    Vector3.Dot(toOther, direction);

                if (forwardDistance <= 0f)
                    continue;

                Vector3 lateral =
                    toOther - direction * forwardDistance;

                bool nearLanding =
                    Mathf.Abs(forwardDistance - reach)
                    <= landingTolerance;

                bool insideWidth =
                    lateral.magnitude <= lateralTolerance;

                if (nearLanding && insideWidth)
                {
                    if (logDependencies)
                    {
                        Debug.Log(
                            $"WHOLE-LINE BLOCK | " +
                            $"{fallingLine.name}/Domino_{i:D3} " +
                            $"blocked by {standingLine.name}");
                    }

                    return true;
                }
            }
        }

        return false;
    }


    private bool BoxesOverlapXZ(
    Vector3 centerA,
    Vector3 halfA,
    Quaternion rotationA,
    Vector3 centerB,
    Vector3 halfB,
    Quaternion rotationB)
    {
        Vector3 aRight =
            rotationA * Vector3.right;

        Vector3 aForward =
            rotationA * Vector3.forward;

        Vector3 bRight =
            rotationB * Vector3.right;

        Vector3 bForward =
            rotationB * Vector3.forward;

        aRight.y = 0f;
        aForward.y = 0f;
        bRight.y = 0f;
        bForward.y = 0f;

        aRight.Normalize();
        aForward.Normalize();
        bRight.Normalize();
        bForward.Normalize();

        Vector3 difference =
            centerB - centerA;

        difference.y = 0f;

        if (IsSeparated(
            difference,
            aRight,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            aForward,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            bRight,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            bForward,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        return true;
    }

    private bool DoesLastDominoHitLine(
    DominoLine fallingLine,
    DominoLine standingLine)
    {
        if (fallingLine == null ||
            standingLine == null)
        {
            return false;
        }

        if (fallingLine.dominoes == null ||
            fallingLine.dominoes.Count < 2)
        {
            return false;
        }

        if (standingLine.dominoes == null ||
            standingLine.dominoes.Count == 0)
        {
            return false;
        }

        Domino last =
            fallingLine.dominoes[
                fallingLine.dominoes.Count - 1];

        Domino previous =
            fallingLine.dominoes[
                fallingLine.dominoes.Count - 2];

        if (last == null || previous == null)
            return false;

        BoxCollider lastBox =
            last.GetComponentInChildren<BoxCollider>();

        if (lastBox == null)
            return false;

        // ============================================
        // DIRECTION LAST DOMINO FALLS
        // ============================================

        Vector3 direction =
            last.transform.position -
            previous.transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return false;

        direction.Normalize();

        // ============================================
        // REAL DOMINO HEIGHT
        // ============================================

        Vector3 scaledSize =
            Vector3.Scale(
                lastBox.size,
                lastBox.transform.lossyScale);

        float height =
            Mathf.Abs(scaledSize.y);

        // Don't use the complete theoretical height.
        //
        // We want the useful contact/landing region,
        // not a huge conservative blocking rectangle.
        float reach =
    height *
    fallReachMultiplier;

        // ============================================
        // LANDING POINT OF TOP OF FALLING DOMINO
        // ============================================

        Vector3 landingPoint =
            last.transform.position +
            direction * reach;

        landingPoint.y =
            last.transform.position.y;

        // Width of the domino across the line.
        float dominoWidth =
            Mathf.Max(
                Mathf.Abs(scaledSize.x),
                Mathf.Abs(scaledSize.z));

        float lateralTolerance =
    dominoWidth *
    widthMultiplier;


        // ============================================
        // CHECK OTHER LINE
        // ============================================

        foreach (Domino other in standingLine.dominoes)
        {
            if (other == null)
                continue;

            Vector3 toOther =
                other.transform.position -
                last.transform.position;

            toOther.y = 0f;

            // Distance forward from our last domino.
            float forwardDistance =
                Vector3.Dot(
                    toOther,
                    direction);

            // Ignore anything behind our last domino.
            if (forwardDistance <= 0f)
                continue;

            // Perpendicular distance from fall line.
            Vector3 projectedPoint =
                last.transform.position +
                direction * forwardDistance;

            Vector3 lateral =
                other.transform.position -
                projectedPoint;

            lateral.y = 0f;

            float lateralDistance =
                lateral.magnitude;

            // ========================================
            // OTHER DOMINO MUST BE NEAR LANDING POINT
            // ========================================

            bool nearLandingDistance =
                Mathf.Abs(
                    forwardDistance - reach)
                <= landingTolerance;

            bool insideWidth =
                lateralDistance
                <= lateralTolerance;

            if (nearLandingDistance &&
                insideWidth)
            {
                return true;
            }
        }

        return false;
    }

    private Vector3 GetWorldHalfSize(
    BoxCollider box)
    {
        Vector3 size =
            Vector3.Scale(
                box.size,
                box.transform.lossyScale);

        return new Vector3(
            Mathf.Abs(size.x) * 0.5f,
            Mathf.Abs(size.y) * 0.5f,
            Mathf.Abs(size.z) * 0.5f);
    }

    private bool FallenBoxIntersectsStandingBox(
        Vector3 fallenCenter,
        Vector3 fallenHalfExtents,
        Quaternion fallenRotation,
        BoxCollider standingBox)
    {
        // ==========================================
        // GET STANDING COLLIDER WORLD DATA
        // ==========================================

        Transform t =
            standingBox.transform;

        Vector3 standingCenter =
            t.TransformPoint(
                standingBox.center);

        Vector3 standingSize =
            Vector3.Scale(
                standingBox.size,
                t.lossyScale);

        Vector3 standingHalfExtents =
            new Vector3(
                Mathf.Abs(standingSize.x) * 0.5f,
                Mathf.Abs(standingSize.y) * 0.5f,
                Mathf.Abs(standingSize.z) * 0.5f);

        Quaternion standingRotation =
            t.rotation;

        // ==========================================
        // TEST USING SAT IN XZ PLANE
        // ==========================================

        return OrientedRectanglesOverlapXZ(
            fallenCenter,
            fallenHalfExtents,
            fallenRotation,
            standingCenter,
            standingHalfExtents,
            standingRotation);
    }

    private bool OrientedRectanglesOverlapXZ(
        Vector3 centerA,
        Vector3 halfA,
        Quaternion rotationA,
        Vector3 centerB,
        Vector3 halfB,
        Quaternion rotationB)
    {
        Vector3 aRight =
            rotationA * Vector3.right;

        Vector3 aForward =
            rotationA * Vector3.forward;

        Vector3 bRight =
            rotationB * Vector3.right;

        Vector3 bForward =
            rotationB * Vector3.forward;

        aRight.y = 0f;
        aForward.y = 0f;
        bRight.y = 0f;
        bForward.y = 0f;

        aRight.Normalize();
        aForward.Normalize();
        bRight.Normalize();
        bForward.Normalize();

        Vector3 difference =
            centerB - centerA;

        difference.y = 0f;

        // Separating Axis Theorem.
        // If separated on ANY axis,
        // rectangles don't overlap.

        if (IsSeparated(
            difference,
            aRight,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            aForward,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            bRight,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        if (IsSeparated(
            difference,
            bForward,
            aRight,
            aForward,
            halfA.x,
            halfA.z,
            bRight,
            bForward,
            halfB.x,
            halfB.z))
        {
            return false;
        }

        // No separating axis found.
        return true;
    }

    private bool IsSeparated(
        Vector3 centerDifference,
        Vector3 axis,
        Vector3 aRight,
        Vector3 aForward,
        float aHalfRight,
        float aHalfForward,
        Vector3 bRight,
        Vector3 bForward,
        float bHalfRight,
        float bHalfForward)
    {
        float centerDistance =
            Mathf.Abs(
                Vector3.Dot(
                    centerDifference,
                    axis));

        float radiusA =
            aHalfRight *
            Mathf.Abs(
                Vector3.Dot(
                    aRight,
                    axis))
            +
            aHalfForward *
            Mathf.Abs(
                Vector3.Dot(
                    aForward,
                    axis));

        float radiusB =
            bHalfRight *
            Mathf.Abs(
                Vector3.Dot(
                    bRight,
                    axis))
            +
            bHalfForward *
            Mathf.Abs(
                Vector3.Dot(
                    bForward,
                    axis));

        return centerDistance >
               radiusA + radiusB;
    }
}