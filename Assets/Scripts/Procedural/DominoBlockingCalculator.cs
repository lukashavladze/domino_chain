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