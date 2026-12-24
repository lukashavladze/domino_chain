using System.Collections.Generic;
using UnityEngine;

public class ProceduralLevelGenerator : MonoBehaviour
{

    private enum LineDirection
    {
        LeftToRight,
        RightToLeft,

        BottomToTop,
        TopToBottom,

        BottomLeftToTopRight,
        TopRightToBottomLeft,

        TopLeftToBottomRight,
        BottomRightToTopLeft
    }
    private enum PathShape
    {
        Straight,
        Arc,
        HalfCircle,
        Circle,
        SCurve,
        UShape,
        StraightHalfCircle,
        Spiral

    }

    private const int TutorialLevels = 3;
    [SerializeField, Min(TutorialLevels + 2)]
    private int campaignLength = 2000;
    private int difficulty;
    private int lineLimit;

    public int Difficulty => difficulty;


    [Header("Calculated Difficulty Targets")]

    [SerializeField]
    private int targetDependencyDepth = 2;

    [SerializeField]
    private float targetAverageUnlocks = 2f;


    [Header("Effective Board Coverage")]
    [SerializeField, Min(0)]
    private int coverageSpacingRadius = 2;


    [Header("Actual Dependency Limits")]

    [SerializeField]
    private bool enforceActualDependencyDepth = true;

    [SerializeField, Min(1)]
    private int maximumActualDependencyDepth = 3;

    [SerializeField]
    private bool enforceActualBlockerLimit = true;

    [SerializeField, Range(1, 5)]
    private int maximumActualBlockersPerLine = 1;

    [Header("Dependency Limit Diagnostics")]

    [SerializeField]
    private bool logDependencyLimitRejections = false;

    private int rejectedDepthLimit;
    private int rejectedActualBlockerLimit;



    [Header("Dependency Difficulty Targets")]

    [SerializeField, Min(0)]
    private int dependencyDepthTolerance = 1;

    [SerializeField, Min(0f)]
    private float averageUnlocksTolerance = 0.25f;

    [SerializeField]
    private bool enforceDependencyTargets = false;


    [Header("Average Blocker Difficulty")]

    [SerializeField, Range(1f, 5f)]
    private float targetAverageBlockers = 1.8f;

    [SerializeField, Range(0f, 1f)]
    private float averageBlockersTolerance = 0.3f;

    [SerializeField]
    private bool enforceAverageBlockers = false;

    [SerializeField]
    private bool relaxBlockerRequirements = true;




    [Header("Free Space Aware Generation")]
    [SerializeField]
    private bool useFreeSpaceTargeting = false;

    [SerializeField, Range(2, 32)]
    private int freeSpaceTargetSamples = 12;

    [SerializeField, Range(2, 12)]
    private int freeSpaceSearchRadius = 6;





    // =========================================================
    // LEVEL
    // =========================================================

    [Header("Level")]
    [Min(1)]
    public int levelNumber = 1;

    [Tooltip("Same level + same seed produces the same puzzle.")]
    public int baseSeed = 12345;

    [Tooltip("Reuse the displayed seed to reproduce a board. Otherwise Generate rolls a new seed.")]
    public bool lockSeed;


    private struct DominoFallArea
    {
        public Vector3 start;
        public Vector3 end;
        public float radius;
        public Vector3 direction;
    }


    [Header("Line End Validation")]

    [Tooltip("Multiplier applied to domino height to determine maximum fall reach.")]
    [SerializeField]
    [Range(0.5f, 1.5f)]
    private float endFallReachMultiplier = 1.0f;

    [Tooltip("Extra width around the falling last domino.")]
    [SerializeField]
    [Range(0f, 0.2f)]
    private float endFallPadding = 0.04f;

    [Header("Real Fall Sweep Validation")]
    [Tooltip("Extra falling reach used during collision validation. 1.10 = 10% extra.")]
    [Range(1f, 1.20f)]
    [SerializeField]
    private float fallDistanceMultiplier = 1.10f;

    [Tooltip("Number of orientations tested while a domino rotates from standing to fallen.")]
    [Range(4, 16)]
    [SerializeField]
    private int fallSweepSamples = 6;

    [Tooltip("Extra safety added to the simulated falling collider.")]
    [Range(0f, 0.1f)]
    [SerializeField]
    private float fallSweepPadding = 0.015f;


    [Header("Physical Line Clearance")]

    [Tooltip("Minimum world-space distance between dominoes belonging to different lines.")]
    [SerializeField]
    private float minimumDominoClearance = 0.05f;

    // =========================================================
    // PREFABS
    // =========================================================

    [Header("Collision Validation Debug")]
    [SerializeField]
    private bool preserveRejectedLevel = false;

    [SerializeField]
    private bool drawRejectedCollision = true;

    [SerializeField]
    private bool logCollisionDetails = true;

    private Domino rejectedFallingDomino;
    private Domino rejectedStandingDomino;

    private Vector3 rejectedSweepCenter;
    private Vector3 rejectedSweepHalfExtents;
    private Quaternion rejectedSweepRotation;

    private float rejectedFallAngle;
    private bool hasRejectedCollision;


    [Header("Prefabs")]

    public Domino dominoPrefab;

    [Tooltip(
        "Prefab containing DominoLine. " +
        "It should NOT contain domino children."
    )]
    public DominoLine linePrefab;


    [Header("Validation")]
    public DominoBlockingCalculator blockingCalculator;
    public ProceduralLevelValidator validator;

    public int maxGenerationAttempts = 50;

    // =========================================================
    // BOARD
    // =========================================================

    [Header("Board")]


    [Tooltip("Distance between neighboring domino grid positions.")]
    [Min(0.01f)]
    public float cellSize = 0.25f;

    [Header("Domino Spacing")]
    [Tooltip("Target distance between domino centers. Independent of board cell size.")]
    [Min(0.05f)]
    [SerializeField]
    private float dominoSpacing = 0.30f;

    [Header("Reveal Coverage")]

    [Tooltip("Extra reveal size beyond one grid cell.")]
    [Min(0f)]
    [SerializeField]
    private float revealOverlap = 0.15f;

    [Tooltip("Height of domino pivot above the ground.")]
    public float groundOffset = 0.5f;

    [Min(0f)]
    [SerializeField]
    private float boardEdgeMargin = 0.25f;


    // =========================================================
    // BOARD GROWTH
    // =========================================================

    [Header("Board Growth")]

    public Transform groundTransform;
    public Renderer groundRenderer;
    public BoardFrame boardFrame;

    // =========================================================
    // PUZZLE GENERATION
    // =========================================================

    [Header("Path Coverage Optimization")]
    [SerializeField, Range(1, 32)]
    private int maxRankedCurvedCandidates = 12;

    [SerializeField, Range(0f, 5f)]
    private float emptyRegionWeight = 1.5f;

    [SerializeField, Range(0f, 3f)]
    private float newCellWeight = 2f;

    private enum PuzzleGenerationMode
    {
        Random,
        BlockerAware
    }

    [Header("Generation Strategy")]

    [Header("Blocker Aware Generation")]

    [Header("Guided Blocker Placement")]

    [Tooltip("How many guided placements to try before giving up on a dependent line.")]
    [Range(5, 100)]
    [SerializeField]
    private int guidedBlockerAttempts = 40;

    [Tooltip("Maximum distance from the desired landing position to a grid cell.")]
    [Min(0.01f)]
    [SerializeField]
    private float guidedLandingTolerance = 0.15f;

    [Tooltip("Log guided placement results.")]
    [SerializeField]
    private bool logGuidedPlacement = false;


    [Tooltip("Maximum initially playable lines in BlockerAware mode.")]
    [Min(1)]
    [SerializeField]
    private int targetStarterLines = 4;

    [Tooltip("Log when a candidate is rejected for creating too many playable lines.")]
    [SerializeField]
    private bool logBlockerAwareRejections = false;


    [SerializeField]
    private PuzzleGenerationMode generationMode =
        PuzzleGenerationMode.Random;

    [Tooltip("Candidate search budget in seconds, capped at 19.25 to leave time for final validation.")]
    [Min(1f)]
    [SerializeField]
    private float generationTimeLimit = 10f;

    [Tooltip("Maximum candidate attempts for each complete level.")]
    [Min(10)]
    [SerializeField]
    private int blockerAwareCandidateLimit = 150;

    private const float MaximumSearchSeconds = 19.25f;
    private float generationStartTime;
    private float generationSearchBudget;
    private readonly Dictionary<(DominoLine Falling, DominoLine Standing), bool> blockerPairs = new();
    private readonly Collider[] playableSweepHits = new Collider[32];
    private readonly Dictionary<Vector2Int, float> freeSpaceScores = new();
    private readonly Dictionary<(Vector2Int Cell, int Gap), bool> clearanceByCell = new();
    private readonly Dictionary<Vector2Int, CurvedPath> spiralPaths = new();
    private readonly Dictionary<(Vector2Int Start, Vector2Int End), (float Score, int NearbyBlockers)>
        guidedStraightScores = new();

    private bool GenerationTimeExpired()
    {
        return Time.realtimeSinceStartup -
            generationStartTime >= generationSearchBudget;
    }

    [Header("Puzzle Generation")]

    [Tooltip("Minimum dominoes in one generated line.")]
    [Min(2)]
    [SerializeField]
    private int minDominoesPerLine = 8;

    [Tooltip("Maximum dominoes in one generated line.")]
    [Min(2)]
    [SerializeField]
    private int maxDominoesPerLine = 16;

    [Tooltip(
        "Distance between rows in grid cells. " +
        "2 means every second row receives dominoes."
    )]
    [Min(1)]
    [SerializeField]
    private int rowSpacing = 2;

    [Header("Generation Diagnostics")]
    [SerializeField]
    private bool logGenerationDiagnostics = true;

    private int rejectedPhysical;
    private int rejectedStarterCount;
    private int rejectedBlockerCount;
    private int acceptedGuidedCurves;
    private int acceptedGuidedStraights;

    [Header("Direction Generation")]

    [SerializeField, Range(0f, 1f)]
    private float targetBoardFill = 0.90f;

    [Min(10)]
    [SerializeField]
    private int maxLineGenerationAttempts = 500;

    [Header("Advanced Curved Shapes")]

    [SerializeField]
    private bool allowSpiralLines = true;

    [SerializeField, Min(2)]
    private int minimumSCurveDominoes = 20;

    [SerializeField, Min(2)]
    private int minimumUShapeDominoes = 20;

    [SerializeField, Min(3)]
    private int minimumSpiralDominoes = 30;

    [SerializeField, Range(10f, 180f)]
    private float minimumShapeTurnDegrees = 40f;

    [Header("Curve First Generation")]

    [SerializeField]
    private bool generateCurvesFirst = true;

    [SerializeField, Range(1, 500)]
    private int curveFirstAttemptBudget = 120;

    [Tooltip("Allow horizontal lines.")]
    [SerializeField]
    private bool allowHorizontalLines = true;

    [Tooltip("Allow vertical lines.")]
    [SerializeField]
    private bool allowVerticalLines = true;

    [Tooltip("Allow 45 degree diagonal lines.")]
    [SerializeField]
    private bool allowDiagonalLines = true;

    [Header("Curved Path Generation")]

    [Tooltip("Allow curved arc-shaped lines.")]
    [SerializeField]
    private bool allowArcLines = true;

    [Tooltip("Allow half-circle lines.")]
    [SerializeField]
    private bool allowHalfCircleLines = true;

    [Tooltip("Allow full-circle lines.")]
    [SerializeField]
    private bool allowCircleLines = true;

    [Tooltip("Allow smooth S-shaped domino lines.")]
    [SerializeField]
    private bool allowSCurveLines = true;

    [Tooltip("Allow U-shaped domino lines.")]
    [SerializeField]
    private bool allowUShapeLines = true;

    [Tooltip("Allow straight lines followed by a half-circle.")]
    [SerializeField]
    private bool allowStraightHalfCircleLines = true;

    [Tooltip("Chance that a generated line will try to be curved instead of straight.")]
    [Range(0f, 1f)]
    [SerializeField]
    private float curvedLineChance = 0.60f;

    [Tooltip("Minimum radius of generated curves, measured in grid cells.")]
    [Min(2)]
    [SerializeField]
    private int minCurveRadius = 3;

    [Tooltip("Maximum radius of generated curves, measured in grid cells.")]
    [Min(2)]
    [SerializeField]
    private int maxCurveRadius = 6;


    // =========================================================
    // BLOCKING
    // =========================================================


    [Header("Blocking Targets")]

    [SerializeField]
    private bool enforcePuzzleStructure = false;

    [Tooltip("Target fraction of lines that have at least one blocker.")]
    [Range(0f, 1f)]
    [SerializeField]
    private float blockerChance = 0.50f;

    [Tooltip("Allowed difference from the target blocked-line percentage.")]
    [Range(0f, 0.50f)]
    [SerializeField]
    private float blockerChanceTolerance = 0.15f;

    [Tooltip("Minimum blockers for a line that is blocked.")]
    [Range(1, 5)]
    [SerializeField]
    private int minBlockersPerLine = 1;

    [Tooltip("Maximum blockers for a line that is blocked.")]
    [Range(1, 5)]
    [SerializeField]
    private int maxBlockersPerLine = 2;

    [Header("Playable Line Targets")]

    [Min(1)]
    [SerializeField]
    private int minInitialPlayableLines = 2;

    [Min(1)]
    [SerializeField]
    private int maxInitialPlayableLines = 5;

    [Header("Puzzle Structure Debug")]

    [SerializeField]
    private bool logPuzzleStructure = true;



    // =========================================================
    // ROTATION
    // =========================================================

    [Header("Domino Rotation")]

    public Vector3 rotationOffset =
        new Vector3(0f, 90f, 0f);


    // =========================================================
    // RUNTIME DEBUG
    // =========================================================

    [Header("Runtime Debug")]

    [SerializeField]
    private int generatedDominoCount;

    [SerializeField]
    private int generatedLineCount;


    // =========================================================
    // INTERNAL DATA
    // =========================================================

    private GridBoard board;

    private Transform generatedRoot;

    private readonly List<DominoLine> generatedLines =
        new List<DominoLine>();


    // =========================================================
    // PUBLIC GENERATE
    // =========================================================

    [Header("Line Spacing")]

    [Tooltip(
    "Empty grid cells between separate DominoLines."
)]
    [Range(0, 3)]
    [SerializeField]
    private int segmentGapCells = 1;

    [SerializeField] private bool useLegacyGenerator;
    public string CampaignSummary { get; private set; }

    readonly Queue<CampaignLayout.Usage> recentShapes = new();

    // Verify the actual contact graph, not just the number of starts.
    static bool HasVariedBlocking<T>(CampaignLayout layout, IEnumerable<T> lines,
        System.Func<T,List<T>> parents, out int multiple, out int longest, out int forks)
    {
        multiple=longest=forks=0;
        int starts=0;
        foreach(var line in lines) if(parents(line).Count==0) starts++;
        if(!layout.AcceptStarters(starts)) return false;

        var depths=new Dictionary<T,int>();
        var lengths=new Dictionary<T,int>();
        var children=new Dictionary<T,int>();
        var incoming=new Dictionary<T,int>();
        var ancestors=new Dictionary<T,HashSet<T>>();
        var visiting=new HashSet<T>();
        bool Visit(T line)
        {
            if(ancestors.ContainsKey(line)) return true;
            if(!visiting.Add(line)) return false;
            var before=new HashSet<T>();
            int depth=1;
            foreach(var parent in parents(line))
            {
                if(!Visit(parent)) return false;
                before.Add(parent);
                before.UnionWith(ancestors[parent]);
                depth=Mathf.Max(depth,depths[parent]+1);
            }
            if(depth>layout.DepthLimit) return false;
            int independent=0, run=0;
            foreach(var parent in parents(line))
            {
                // A prerequisite already needed by another parent isn't another lock.
                if(parents(line).Exists(b=>ancestors[b].Contains(parent))) continue;
                children.TryGetValue(parent,out int count);
                children[parent]=count+1;
                independent++;
                run=lengths[parent]+1;
            }
            incoming[line]=independent;
            depths[line]=depth;
            lengths[line]=independent==1 ? run : 0;
            ancestors[line]=before;
            visiting.Remove(line);
            return true;
        }

        var solo=new Dictionary<T,int>();
        foreach(var line in lines)
        {
            if(!Visit(line)) return false;
            if(depths[line]==1) continue;
            if(lengths[line]==0) multiple++;
            longest=Mathf.Max(longest,lengths[line]);
            int roots=0;
            T root=default;
            foreach(var prerequisite in ancestors[line])
                if(depths[prerequisite]==1) { roots++; root=prerequisite; }
            if(roots!=1) continue;
            solo.TryGetValue(root,out int count);
            if(count>=5) return false;
            solo[root]=count+1;
        }
        foreach(int count in children.Values) if(count>=2) forks++;
        bool accepted=longest<=5 && multiple>=layout.MinimumMulti && forks>=layout.MinimumBranches;
        if(accepted) layout.Summary.RecordRoutes(depths,incoming,children);
        return accepted;
    }

    public bool TryBuildCampaign()
    {
        if (!ValidateSettings() || !blockingCalculator || !validator || dominoSpacing <= 0 || levelNumber < 1)
            return false;

        var size = CalculateGroundSize();
        var center = groundRenderer.bounds.center;
        center.y = transform.position.y + groundOffset;
        ClearLevel();
        string rejection = "No candidate met the five-shape, turn and coverage limits.";
        var box=dominoPrefab.GetComponent<BoxCollider>();
        bool preview=box && box.center==Vector3.zero && rotationOffset==new Vector3(0,90,0);
        var tileSize=preview ? Vector3.Scale(box.size,box.transform.localScale) : Vector3.zero;
        bool triedContacts=false, triedDependencies=false;
        int attemptLimit = preview ? 3072 : 1024;
        // Rank a bounded batch, then try every candidate in order if live clearance disagrees.
        IEnumerable<CampaignLayout> RankedLayouts()
        {
            var history=lockSeed ? null : recentShapes;
            var batch=new List<(CampaignLayout layout,float penalty)>();
            int stop=attemptLimit;
            // Negative attempts are reserved for the freeform pass. Keep the
            // fallback's original seed sequence and full attempt budget intact.
            const int freeformAttempts=256;
            var searchTime=System.Diagnostics.Stopwatch.StartNew();
            for(int attempt=preview ? -freeformAttempts : 0;attempt<attemptLimit;attempt++)
            {
                // Spend extra time only on failed searches. Preserve the original
                // seed order, valid batches and the separate fallback budget.
                if(attempt<0 && batch.Count==0 && searchTime.ElapsedMilliseconds>=13500)
                    attempt=0;
                var candidate=new CampaignLayout(levelNumber,baseSeed,campaignLength,attempt<0 ? -freeformAttempts-attempt-1 : attempt,
                    size,dominoSpacing,cellSize,coverageSpacingRadius,
                    attempt<0 ? blockingCalculator : null,tileSize);
                if(candidate.ShapeCount>=CampaignLayout.MinimumShapes && candidate.Coverage>=CampaignLayout.MinimumCoverage)
                {
                    bool valid=!preview;
                    if(preview)
                    {
                        triedContacts=true;
                        var graph=blockingCalculator.PreviewContacts(candidate.Chains,tileSize);
                        triedDependencies|=graph!=null;
                        if(graph!=null && HasVariedBlocking<int>(candidate,System.Linq.Enumerable.Range(0,graph.Count),
                            i=>graph[i],out int multi,out int run,out int branches))
                        {
                            candidate.Summary.RecordBlocking(graph.Count,multi,run,branches);
                            valid=true;
                        }
                    }
                    if(valid)
                    {
                        candidate.Summary.RecordLayout(candidate,size);
                        if(batch.Count==0) stop=attempt<0 ? Mathf.Min(0,attempt+4) : Mathf.Min(attemptLimit,attempt+193);
                        batch.Add((candidate,candidate.Summary.Penalty(history)));
                    }
                }
                if(attempt!=-1 && batch.Count<7 && attempt+1<stop) continue;
                batch.Sort((a,b)=>a.penalty.CompareTo(b.penalty));
                foreach(var entry in batch) yield return entry.layout;
                batch.Clear();
                stop=attemptLimit;
            }
        }
        foreach(var layout in RankedLayouts())
        {
            CreateGeneratedRoot();
            foreach (var path in layout.Chains)
            {
                var line = Instantiate(linePrefab, generatedRoot);
                line.name = $"Chain_{generatedLines.Count+1:00}";
                for (int i = 0; i < path.Count; i++)
                {
                    var tile = Instantiate(dominoPrefab, line.transform);
                    tile.name = $"Domino_{i:000}";
                    tile.SetRevealSize(cellSize + revealOverlap);
                    var tangent = path[Mathf.Min(i+1,path.Count-1)] - path[Mathf.Max(i-1,0)];
                    var facing = Quaternion.LookRotation(new Vector3(tangent.x,0,tangent.y));
                    tile.transform.SetPositionAndRotation(center + new Vector3(path[i].x,0,path[i].y),
                        facing * Quaternion.Euler(rotationOffset));
                }
                line.AutoConnect();
                generatedLines.Add(line);
            }

            if (!blockingCalculator.BuildClearance(generatedLines,true))
            {
                rejection="Mutual obstruction or missing collider.";
                generatedRoot.gameObject.SetActive(false);
                ClearLevel();
                continue;
            }
            rejection="The physical dependency graph failed solvability or difficulty checks.";
            if (validator.IsLevelSolvable(generatedLines) &&
                HasVariedBlocking(layout,generatedLines,line=>line.blockedByLines,
                    out int multiple,out int longest,out int forks))
            {
                int starters=layout.Starters;
                generatedLineCount = generatedLines.Count;
                foreach (var line in generatedLines) generatedDominoCount += line.dominoes.Count;
                difficulty = Mathf.RoundToInt(100f * layout.Blocked / generatedLineCount);
                if (!lockSeed)
                {
                    layout.Summary.RecordBlocking(generatedLineCount,multiple,longest,forks);
                    recentShapes.Enqueue(layout.Summary);
                    if (recentShapes.Count > 10) recentShapes.Dequeue();
                }
                CampaignSummary = $"Level {levelNumber} • {layout.Theme} • {layout.Coverage:P1} coverage • {layout.Summary.Dominant} {layout.Summary.Share(layout.Summary.Dominant):P1} • " +
                    $"{starters} available • {layout.Blocked} blocked • {multiple} multi-blocked • longest single run {longest} • depth {PuzzleDifficultyAnalyzer.Analyze(generatedLines).maxDepth} • {forks} forks • {layout.AverageLength:F1} tiles/line";
                return true;
            }
            generatedRoot.gameObject.SetActive(false);
            ClearLevel();
        }
        if(triedContacts && rejection.StartsWith("No candidate"))
            rejection=triedDependencies ? "Contact graphs failed starter, solvability or difficulty checks." : "No candidate passed physical clearance.";
        Debug.LogError($"No valid layout for level {levelNumber} and seed {baseSeed}. {rejection} No prefab saved.");
        return false;
    }

    public void GenerateLevel()
    {
        if (!useLegacyGenerator)
        {
            if (!lockSeed) baseSeed = System.Guid.NewGuid().GetHashCode() & int.MaxValue;
            if (TryBuildCampaign()) SetGroundSize(FitLevelGround(generatedRoot, CalculateGroundSize()));
            return;
        }
        generationStartTime = Time.realtimeSinceStartup;
        generationSearchBudget = Mathf.Min(generationTimeLimit, MaximumSearchSeconds);
        UpdateDifficultySettings();

        if (!ValidateSettings())
            return;

        if (blockingCalculator == null)
        {
            Debug.LogError(
                "DominoBlockingCalculator is not assigned.");

            return;
        }

        if (validator == null)
        {
            Debug.LogError(
                "ProceduralLevelValidator is not assigned.");

            return;
        }

        Vector2 groundSize =
            CalculateGroundSize();

        ResizeGround(groundSize);

        // Resize premium frame to match new Ground.
        if (boardFrame != null)
        {
            boardFrame.Resize();
        }

        int columns =
            CalculateColumns();

        int rows =
            CalculateRows();

        Vector3 boardCenter =
            groundRenderer != null
                ? groundRenderer.bounds.center
                : transform.position;

        boardCenter.y =
            transform.position.y;

        // =====================================================
        // TRY MULTIPLE GENERATIONS
        // =====================================================

        for (int attempt = 0;
      attempt < maxGenerationAttempts;
      attempt++)
        {
            if (GenerationTimeExpired())
            {
                Debug.LogWarning(
                    $"GENERATION TIME LIMIT REACHED | " +
                    $"Level={levelNumber} | " +
                    $"Limit={generationSearchBudget:F1}s");

                break;
            }
            // ---------------------------------------------
            // CLEAR PREVIOUS ATTEMPT
            // ---------------------------------------------
            hasRejectedCollision = false;

            rejectedFallingDomino = null;
            rejectedStandingDomino = null;

            rejectedSweepCenter = Vector3.zero;
            rejectedSweepHalfExtents = Vector3.zero;
            rejectedSweepRotation = Quaternion.identity;
            rejectedFallAngle = 0f;
            ClearLevel();

            // ---------------------------------------------
            // IMPORTANT:
            // Different seed for every retry.
            // ---------------------------------------------

            int seed =
                baseSeed +
                levelNumber * 7919 +
                attempt * 104729;

            Random.InitState(seed);

            // ---------------------------------------------
            // CREATE BOARD
            // ---------------------------------------------

            board =
                new GridBoard(
                    columns,
                    rows,
                    cellSize,
                    boardCenter);

            // ---------------------------------------------
            // CREATE ROOT
            // ---------------------------------------------

            CreateGeneratedRoot();

            generatedDominoCount = 0;
            generatedLineCount = 0;

            generatedLines.Clear();

            // ---------------------------------------------
            // GENERATE GEOMETRY
            // ---------------------------------------------

            legacyCurves.Clear();
            GenerateSegmentedCoverage();
            var distinctShapes = new HashSet<PathShape>();
            foreach (var line in generatedLines)
                if (line) distinctShapes.Add(legacyCurves.TryGetValue(line,out var kind) ? kind : PathShape.Straight);
            legacyCurves.Clear();
            if (distinctShapes.Count < CampaignLayout.MinimumShapes)
            {
                ClearLevel();
                continue;
            }
            int occupiedCells = 0;

            for (int x = 0; x < board.Width; x++)
            {
                for (int y = 0; y < board.Height; y++)
                {
                    if (board.IsOccupied(new Vector2Int(x, y)))
                    {
                        occupiedCells++;
                    }
                }
            }

            float actualFill =
                (float)occupiedCells /
                (board.Width * board.Height);

            // ---------------------------------------------
            // MAKE SURE CONNECTIONS ARE CURRENT
            // ---------------------------------------------

            foreach (DominoLine line in generatedLines)
            {
                if (line != null)
                    line.AutoConnect();
            }

            // ---------------------------------------------
            // FINAL PHYSICAL FALL VALIDATION
            // ---------------------------------------------

            // ---------------------------------------------
            // CALCULATE REAL GEOMETRIC BLOCKERS FIRST
            // ---------------------------------------------

            blockingCalculator.CalculateBlocking(generatedLines, blockerPairs);

            // ---------------------------------------------
            // CHECK SOLVABILITY OF DEPENDENCIES
            // ---------------------------------------------

            bool dependencySolvable =
                validator.IsLevelSolvable(
                    generatedLines);

            if (!dependencySolvable)
            {
                Debug.LogWarning(
                    $"INVALID DEPENDENCY LAYOUT | " +
                    $"Attempt {attempt + 1} | " +
                    $"Seed {seed} | Regenerating..."
                );

                continue;
            }

            // ---------------------------------------------
            // CHECK PHYSICAL FALLS IN A PLAYABLE ORDER
            // ---------------------------------------------

            if (!ValidatePlayableFallOrder())
            {
                Debug.LogWarning(
                    $"INVALID PLAYABLE PHYSICAL LAYOUT | " +
                    $"Attempt {attempt + 1} | " +
                    $"Seed {seed}");

                if (preserveRejectedLevel)
                {
                    Debug.LogWarning(
                        "DEBUG: Rejected level preserved. " +
                        "Inspect the highlighted dominoes in Scene view.");

                    return;
                }

                continue;
            }
            // =====================================================
            // BLOCKER-AWARE STARTER LINE VALIDATION
            // =====================================================

            if (generationMode == PuzzleGenerationMode.BlockerAware)
            {
                int playableCount = CountInitiallyPlayableLines();

                if (playableCount > targetStarterLines)
                {
                    Debug.LogWarning(
                        $"TOO MANY STARTERS | " +
                        $"Playable={playableCount} | " +
                        $"Maximum={targetStarterLines}");

                    continue;
                }
            }

            if (!ValidatePuzzleStructure())
            {
                Debug.LogWarning(
                    $"PUZZLE STRUCTURE REJECTED | " +
                    $"Attempt {attempt + 1} | Seed {seed}");

                continue;
            }



            PuzzleDifficultyAnalyzer.Result metrics =
                PuzzleDifficultyAnalyzer.Analyze(generatedLines);


            Debug.Log(
                $"PUZZLE DIFFICULTY ANALYSIS | " +
                $"Lines={metrics.totalLines} | " +
                $"Starters={metrics.initialPlayable} | " +
                $"Blocked={metrics.blockedLines} | " +
                $"TotalBlockerLinks={metrics.blockerLinks} | " +
                $"AverageBlockers={metrics.averageBlockersPerBlockedLine:F2} | " +
                $"MaxBlockers={metrics.maximumBlockersOnLine} | " +
                $"MultiBlocked={metrics.multiBlockedLines} | " +
                $"MaxDepth={metrics.maxDepth} | " +
                $"MaxPrerequisiteSteps={metrics.maximumPrerequisiteSteps} | " +
                $"AveragePrerequisiteSteps={metrics.averagePrerequisiteSteps:F2} | " +
                $"AverageUnlocksProductive={metrics.averageUnlocks:F2} | " +
                $"AverageUnlocksAllMoves={metrics.averageUnlocksAllMoves:F2} | " +
                $"MaxUnlocksOneMove={metrics.maximumUnlocksFromOneMove} | " +
                $"ProductiveMoves={metrics.productiveMoves} | " +
                $"Solvable={metrics.solvable}"
            );


            // Check solvability.
            if (!metrics.solvable)
                continue;

            // Check requested difficulty.
            if (!MatchesDifficulty(metrics))
            {
                Debug.LogWarning(
                    $"DIFFICULTY MISMATCH | " +
                    $"Requested={difficulty} | " +
                    $"Starters={metrics.initialPlayable} | " +
                    $"Blocked={metrics.blockedLines}/{metrics.totalLines} | " +
                    $"Depth={metrics.maxDepth}");

                // Reject this attempt and generate another.
                continue;
            }

            // Log actual difficulty.
            Debug.Log(
                $"DIFFICULTY {difficulty}/100 | " +
                $"Lines={metrics.totalLines} | " +
                $"Starters={metrics.initialPlayable} | " +
                $"Blocked={metrics.blockedLines} | " +
                $"Dependencies={metrics.blockerLinks} | " +
                $"MultiBlocked={metrics.multiBlockedLines} | " +
                $"Depth={metrics.maxDepth} | " +
                $"AverageUnlocks={metrics.averageUnlocks:F2}");

            // Level accepted.
            Debug.Log(
                $"VALID LEVEL {levelNumber} | " +
                $"Attempt {attempt + 1} | " +
                $"Ground {groundSize.x:F2} x {groundSize.y:F2} | " +
                $"Grid {columns} x {rows} | " +
                $"Lines {generatedLineCount} | " +
                $"Dominoes {generatedDominoCount} | " +
                $"Seed {seed}");

            DebugGeneratedDependencies();

            return;

        }

        // =====================================================
        // FAILED ALL ATTEMPTS
        // =====================================================

        ClearLevel();

        Debug.LogError(
            $"FAILED to generate solvable Level {levelNumber} " +
            $"after {maxGenerationAttempts} attempts.");
    }





    private float ScoreCandidatePathCoverage(
        IEnumerable<Vector2Int> pathCells,
        HashSet<Vector2Int> occupiedBefore)
    {
        if (pathCells == null)
            return float.MinValue;

        float score = 0f;

        HashSet<Vector2Int> uniqueCells =
            new HashSet<Vector2Int>();

        foreach (Vector2Int cell in pathCells)
        {
            if (!board.IsInside(cell))
                return float.MinValue;

            if (!uniqueCells.Add(cell))
                continue;

            if (occupiedBefore.Contains(cell))
                return float.MinValue;

            // Reward actual new coverage.
            score += newCellWeight;

            // Reward cells surrounded by unused board space.
            float freeSpace =
                ScoreFreeSpaceAround(
                    board.CellToWorld(cell));

            score += freeSpace * emptyRegionWeight;
        }

        return score;
    }



    private float ScoreFreeSpaceAround(Vector3 worldPosition)
    {
        Vector2Int center = board.WorldToCell(worldPosition);
        if (freeSpaceScores.TryGetValue(center, out float score))
            return score;

        score = 0f;

        for (int x = -freeSpaceSearchRadius;
             x <= freeSpaceSearchRadius;
             x++)
        {
            for (int y = -freeSpaceSearchRadius;
                 y <= freeSpaceSearchRadius;
                 y++)
            {
                Vector2Int cell = new Vector2Int(
                    center.x + x,
                    center.y + y);

                if (!board.IsInside(cell))
                    continue;

                if (!IsCellClearFromOtherLines(
                        cell,
                        segmentGapCells))
                    continue;

                float distance = Mathf.Sqrt(x * x + y * y);

                float weight = 1f -
                    distance / (freeSpaceSearchRadius * 1.5f);

                score += Mathf.Max(0.1f, weight);
            }
        }

        freeSpaceScores.Add(center, score);
        return score;
    }

    private bool TrySelectFreeSpaceBlocker(
        out DominoLine selectedLine,
        out Domino selectedDomino)
    {
        selectedLine = null;
        selectedDomino = null;

        if (generatedLines.Count == 0)
            return false;

        float bestScore = float.NegativeInfinity;

        int samples = useFreeSpaceTargeting
            ? freeSpaceTargetSamples
            : 1;

        for (int i = 0; i < samples; i++)
        {
            DominoLine line = generatedLines[
                Random.Range(0, generatedLines.Count)];

            if (line == null ||
                line.dominoes == null ||
                line.dominoes.Count == 0)
                continue;

            Domino domino = line.dominoes[
                Random.Range(0, line.dominoes.Count)];

            if (domino == null)
                continue;

            float score = useFreeSpaceTargeting
                ? ScoreFreeSpaceAround(domino.transform.position)
                : 0f;

            if (selectedDomino == null || score > bestScore)
            {
                bestScore = score;
                selectedLine = line;
                selectedDomino = domino;
            }
        }

        return selectedDomino != null;
    }



    private bool DoesPlayableDominoHitStandingLine(
     Domino fallingDomino,
     DominoLine fallingLine,
     Vector3 fallDirection,
     HashSet<DominoLine> standingLines)
    {
        if (fallingDomino == null ||
            fallingLine == null ||
            standingLines == null)
        {
            return false;
        }

        BoxCollider box =
            fallingDomino.GetComponentInChildren<BoxCollider>();

        if (box == null)
            return false;


        fallDirection.y = 0f;

        if (fallDirection.sqrMagnitude <
            0.001f)
        {
            return false;
        }

        fallDirection.Normalize();


        // =====================================================
        // COLLIDER SIZE
        // =====================================================

        Vector3 scale =
            box.transform.lossyScale;

        scale.x = Mathf.Abs(scale.x);
        scale.y = Mathf.Abs(scale.y);
        scale.z = Mathf.Abs(scale.z);


        Vector3 size =
            Vector3.Scale(
                box.size,
                scale);


        Vector3 halfExtents =
            size * 0.5f;

        halfExtents.x += fallSweepPadding;
        halfExtents.y += fallSweepPadding;
        halfExtents.z += fallSweepPadding;


        // =====================================================
        // REAL COLLIDER CENTER
        // =====================================================

        Vector3 standingCenter =
            box.transform.TransformPoint(
                box.center);


        // Approximate pivot at bottom of collider.
        Vector3 pivot =
            standingCenter -
            box.transform.up *
            (size.y * 0.5f);


        // =====================================================
        // FALL ROTATION AXIS
        // =====================================================

        Vector3 rotationAxis =
            Vector3.Cross(
                Vector3.up,
                fallDirection);

        if (rotationAxis.sqrMagnitude <
            0.001f)
        {
            return false;
        }

        rotationAxis.Normalize();


        int samples =
            Mathf.Max(
                4,
                fallSweepSamples);


        // =====================================================
        // SIMULATE ROTATION FROM STANDING -> FALLEN
        // =====================================================

        for (int i = 1;
             i <= samples;
             i++)
        {
            float t =
                i / (float)samples;

            float angle =
                Mathf.Lerp(
                    5f,
                    90f,
                    t);


            Quaternion deltaRotation =
                Quaternion.AngleAxis(
                    angle,
                    rotationAxis);


            // Rotate collider center around its bottom pivot.
            Vector3 center =
    pivot +
    deltaRotation *
    (standingCenter - pivot);

            // Extend the predicted falling reach by 5�10%.
            Vector3 fallOffset = center - standingCenter;

            float forwardDistance =
                Mathf.Max(0f, Vector3.Dot(fallOffset, fallDirection));

            center += fallDirection *
                (forwardDistance * (fallDistanceMultiplier - 1f));


            Quaternion rotation =
                deltaRotation *
                box.transform.rotation;


            Collider[] hits = playableSweepHits;
            int hitCount = Physics.OverlapBoxNonAlloc(
                center, halfExtents, hits, rotation, ~0, QueryTriggerInteraction.Ignore);
            if (hitCount == hits.Length)
            {
                // A full buffer may omit a collider, so query again without a limit.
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


                // -----------------------------------------
                // Ignore ourselves
                // -----------------------------------------

                if (other == fallingDomino)
                    continue;


                // -----------------------------------------
                // Same line is intentional
                // -----------------------------------------

                if (other.ownerLine ==
                    fallingLine)
                {
                    continue;
                }


                DominoLine otherLine =
                    other.ownerLine;

                if (otherLine == null)
                    continue;


                // =================================================
                // MOST IMPORTANT PART:
                //
                // If that line was already cleared earlier
                // in our simulated solution, its dominoes
                // are NOT standing anymore.
                //
                // Therefore IGNORE it.
                // =================================================

                if (!standingLines.Contains(
                        otherLine))
                {
                    continue;
                }


                if (!hasRejectedCollision)
                {
                    hasRejectedCollision = true;

                    rejectedFallingDomino = fallingDomino;
                    rejectedStandingDomino = other;

                    rejectedSweepCenter = center;
                    rejectedSweepHalfExtents = halfExtents;
                    rejectedSweepRotation = rotation;

                    rejectedFallAngle = angle;
                }

                if (logCollisionDetails)
                {
                    Debug.LogWarning(
                        $"PLAYABLE FALL COLLISION | " +
                        $"{fallingLine.name}/{fallingDomino.name} -> " +
                        $"{otherLine.name}/{other.name} | " +
                        $"Angle={angle:F1} | " +
                        $"FallDirection={fallDirection} | " +
                        $"SweepCenter={center} | " +
                        $"SweepHalfExtents={halfExtents}",
                        fallingDomino);
                }

                return true;
            }
        }

        return false;
    }

    private List<Vector3> SamplePath(
    List<Vector3> controlPoints,
    float spacing)
    {
        List<Vector3> result = new List<Vector3>();

        if (controlPoints == null ||
            controlPoints.Count < 2 ||
            spacing <= 0f)
            return result;

        result.Add(controlPoints[0]);

        float distanceSinceLast = 0f;

        for (int i = 1; i < controlPoints.Count; i++)
        {
            Vector3 a = controlPoints[i - 1];
            Vector3 b = controlPoints[i];

            Vector3 delta = b - a;
            float length = delta.magnitude;

            if (length < 0.0001f)
                continue;

            Vector3 direction = delta / length;
            float traveled = 0f;

            while (distanceSinceLast + length - traveled
                   >= spacing - 0.00001f)
            {
                float step = spacing - distanceSinceLast;

                traveled += step;

                Vector3 point = a + direction * traveled;
                result.Add(point);

                distanceSinceLast = 0f;
            }

            distanceSinceLast += length - traveled;
        }

        return result;
    }


    private bool TryFindNearestFreeCell(
    Vector3 worldPosition,
    out Vector2Int nearestCell)
    {
        nearestCell = default(Vector2Int);

        if (board == null)
            return false;

        Vector2Int center = board.WorldToCell(worldPosition);

        int radius = Mathf.Max(
            1,
            Mathf.CeilToInt(guidedLandingTolerance / cellSize) + 1
        );

        float maxDistanceSqr =
            guidedLandingTolerance * guidedLandingTolerance;

        float bestDistanceSqr = float.MaxValue;
        bool found = false;

        for (int x = -radius; x <= radius; x++)
        {
            for (int y = -radius; y <= radius; y++)
            {
                Vector2Int cell = new Vector2Int(
                    center.x + x,
                    center.y + y
                );

                if (!board.IsInside(cell))
                    continue;

                if (board.IsOccupied(cell))
                    continue;

                Vector3 position = board.CellToWorld(cell);
                Vector3 difference = position - worldPosition;
                difference.y = 0f;

                float distanceSqr = difference.sqrMagnitude;

                if (distanceSqr > maxDistanceSqr)
                    continue;

                if (distanceSqr < bestDistanceSqr)
                {
                    bestDistanceSqr = distanceSqr;
                    nearestCell = cell;
                    found = true;
                }
            }
        }

        return found;
    }   


    private bool TryGenerateGuidedBlockedLine(int lineIndex)
    {
        if (generatedLines.Count == 0)
            return false;

        BoxCollider targetBox =
            dominoPrefab.GetComponentInChildren<BoxCollider>();

        if (targetBox == null)
            return false;

        Vector3 scaledSize = Vector3.Scale(
            targetBox.size,
            targetBox.transform.lossyScale);

        float dominoHeight = Mathf.Abs(scaledSize.y);

        float desiredReach =
            dominoHeight * blockingCalculator.fallReachMultiplier;

        int requestedBlockers = ChooseTargetBlockerCount();

        HashSet<Vector2Int> occupied =
            CaptureOccupiedCells();

        List<(
    List<Vector2Int> path,
    float score,
    int nearbyBlockers)> candidates =
        new List<(
            List<Vector2Int>,
            float,
            int)>();

        // Phase 1: Search for promising empty-space placements.
        for (int attempt = 0;
             attempt < guidedBlockerAttempts &&
             !GenerationTimeExpired();
             attempt++)
        {
            if (!TrySelectFreeSpaceBlocker(
        out DominoLine blockerLine,
        out Domino targetDomino))
            {
                continue;
            }

            LineDirection direction =
                GetRandomLineDirection();

            Vector2Int step =
                GetDirectionStep(direction);

            Vector3 forward =
                new Vector3(step.x, 0f, step.y).normalized;

            if (forward.sqrMagnitude < 0.001f)
                continue;

            Vector3 desiredEnd =
                targetDomino.transform.position -
                forward * desiredReach;

            if (!TryFindNearestFreeCell(
                    desiredEnd,
                    out Vector2Int endCell))
            {
                continue;
            }

            int length = Random.Range(
                minDominoesPerLine,
                maxDominoesPerLine + 1);

            Vector2Int startCell =
                endCell - step * (length - 1);

            List<Vector2Int> path =
                TryCreateStraightPath(
                    startCell,
                    step,
                    length);

            if (path == null || path.Count != length)
                continue;

            // The same endpoints define the same full straight path until occupancy changes.
            var key = (path[0], path[path.Count - 1]);
            if (!guidedStraightScores.TryGetValue(key, out var ranking))
            {
                ranking = (float.MinValue, 0);
                if (IsCandidateEndSafe(path))
                {
                    float existingScore = ScoreGuidedStraightCoverage(path, occupied);
                    float coverageScore = ScoreCandidatePathCoverage(path, occupied);
                    if (existingScore != float.MinValue && coverageScore != float.MinValue)
                    {
                        float score = existingScore + coverageScore;
                        if (score != float.MinValue)
                            ranking = (score, EstimateNearbyBlockerLines(path, 3));
                    }
                }

                guidedStraightScores.Add(key, ranking);
            }

            if (ranking.Score != float.MinValue)
                candidates.Add((path, ranking.Score, ranking.NearbyBlockers));
        }

        // Phase 2: Try candidates with the best coverage first.
        candidates.Sort((a, b) =>
        {
            // Prefer candidates close to the requested
            // number of distinct blocker lines.
            int aPotential = Mathf.Min(
                a.nearbyBlockers, requestedBlockers);

            int bPotential = Mathf.Min(
                b.nearbyBlockers, requestedBlockers);

            int comparison =
                bPotential.CompareTo(aPotential);

            if (comparison != 0)
                return comparison;

            // Use coverage as secondary priority.
            return b.score.CompareTo(a.score);
        });

        for (int i = 0;
             i < candidates.Count &&
             !GenerationTimeExpired();
             i++)
        {
            

            DominoLine candidate =
                CreateProceduralLine(
                    candidates[i].path,
                    lineIndex);

            if (candidate == null)
                continue;

            int desiredBlockers =
    GetRequiredBlockersForAttempt(
        requestedBlockers,
        i,
        candidates.Count);

            if (TryAcceptGeneratedLine(
                    candidate,
                    occupied,
                    true,
                    desiredBlockers))
            {
                if (logGuidedPlacement)
                {
                    Debug.Log(
                        $"GUIDED COVERAGE ACCEPTED | " +
                        $"Line={candidate.name} | " +
                        $"Score={candidates[i].score:F1} | " +
                        $"Blockers={candidate.blockedByLines.Count}");
                }

                return true;
            }
        }

        return false;
    }



    private float ScoreGuidedStraightCoverage(
        List<Vector2Int> path,
        HashSet<Vector2Int> occupied)
    {
        if (path == null || path.Count < 2)
            return float.MinValue;

        float score = 0f;

        foreach (Vector2Int cell in path)
        {
            if (occupied.Contains(cell))
                return float.MinValue;

            // Reward placing dominoes away from crowded cells.
            int freeNeighbors = 0;

            for (int x = -2; x <= 2; x++)
            {
                for (int y = -2; y <= 2; y++)
                {
                    Vector2Int neighbor =
                        cell + new Vector2Int(x, y);

                    if (neighbor.x < 0 ||
                        neighbor.y < 0 ||
                        neighbor.x >= board.Width ||
                        neighbor.y >= board.Height)
                    {
                        continue;
                    }

                    if (!occupied.Contains(neighbor))
                        freeNeighbors++;
                }
            }

            score += 1f + freeNeighbors * 0.04f;
        }

        return score;
    }




    private List<Vector3> CreateSCurve(
        Vector3 start,
        Vector3 forward,
        float length,
        float width,
        float spacing)
    {
        List<Vector3> points = new List<Vector3>();

        forward.y = 0f;
        forward.Normalize();

        Vector3 right =
            Vector3.Cross(Vector3.up, forward).normalized;

        // Two opposite bends with smooth tangents.
        int steps = Mathf.Max(
            40,
            Mathf.CeilToInt(length / 0.04f));

        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;

            // S-shaped transition from one side to the other.
            // Zero lateral slope at both endpoints.
            float smooth = t * t * (3f - 2f * t);

            float lateral = (smooth - 0.5f) * width;

            Vector3 position =
                start +
                forward * (length * t) +
                right * lateral;

            points.Add(position);
        }

        return SamplePath(points, spacing);
    }


    private List<Vector3> CreateUShape(
        Vector3 start,
        Vector3 forward,
        float legLength,
        float radius,
        float spacing)
    {
        List<Vector3> points = new List<Vector3>();

        forward.y = 0f;
        forward.Normalize();

        Vector3 right =
            Vector3.Cross(Vector3.up, forward).normalized;

        // First straight leg.
        int straightSteps = Mathf.Max(
            12,
            Mathf.CeilToInt(legLength / 0.04f));

        for (int i = 0; i <= straightSteps; i++)
        {
            float t = i / (float)straightSteps;

            points.Add(
                start + forward * (legLength * t));
        }

        Vector3 firstLegEnd =
            start + forward * legLength;

        // Semicircle joining both legs.
        Vector3 circleCenter =
            firstLegEnd + right * radius;

        int curveSteps = Mathf.Max(
            24,
            Mathf.CeilToInt(Mathf.PI * radius / 0.04f));

        for (int i = 1; i <= curveSteps; i++)
        {
            float angle =
                Mathf.PI * i / curveSteps;

            Vector3 position =
                circleCenter
                - right * (Mathf.Cos(angle) * radius)
                + forward * (Mathf.Sin(angle) * radius);

            points.Add(position);
        }

        // Second straight leg, returning in the opposite direction.
        Vector3 secondLegStart =
            firstLegEnd + right * (2f * radius);

        for (int i = 1; i <= straightSteps; i++)
        {
            float t = i / (float)straightSteps;

            points.Add(
                secondLegStart - forward * (legLength * t));
        }

        return SamplePath(points, spacing);
    }





    private bool MatchesDifficulty(
        PuzzleDifficultyAnalyzer.Result metrics)
    {
        if (!metrics.solvable || metrics.totalLines < 2)
            return false;

        if (levelNumber <= TutorialLevels && metrics.totalLines < Mathf.Max(8, lineLimit - 2))
            return false;

        int starterTolerance =
            generationMode == PuzzleGenerationMode.BlockerAware
                ? 0
                : 1;

        if (Mathf.Abs(
                metrics.initialPlayable - targetStarterLines)
            > starterTolerance)
            return false;

        float actualBlockerRatio =
            (float)metrics.blockedLines / metrics.totalLines;

        float minimumBlockerRatio =
            Mathf.Max(0f, blockerChance - 0.20f);

        if (actualBlockerRatio < minimumBlockerRatio)
            return false;

        if (enforceDependencyTargets)
        {
            if (Mathf.Abs(
                    metrics.maxDepth - targetDependencyDepth)
                > dependencyDepthTolerance)
                return false;

            if (Mathf.Abs(
                    metrics.averageUnlocks - targetAverageUnlocks)
                > averageUnlocksTolerance)
                return false;
        }

        if (enforceAverageBlockers &&
            metrics.blockedLines > 0)
        {
            if (Mathf.Abs(
                    metrics.averageBlockersPerBlockedLine -
                    targetAverageBlockers) >
                averageBlockersTolerance)
            {
                return false;
            }
        }


        return true;
    }





    private List<Vector3> CreateStraightHalfCircle(
    Vector3 start,
    Vector3 forward,
    float straightLength,
    float radius,
    float spacing)
    {
        List<Vector3> points = new List<Vector3>();

        forward.y = 0f;
        forward.Normalize();

        Vector3 right = Vector3.Cross(
            Vector3.up, forward).normalized;

        // Straight segment.
        int straightSteps = Mathf.Max(
            2, Mathf.CeilToInt(straightLength / 0.05f));

        for (int i = 0; i <= straightSteps; i++)
        {
            float t = i / (float)straightSteps;

            points.Add(
                start + forward * (straightLength * t));
        }

        Vector3 straightEnd =
            start + forward * straightLength;

        // Circle center to the right of the straight end.
        Vector3 circleCenter =
            straightEnd + right * radius;

        int curveSteps = Mathf.Max(
            12, Mathf.CeilToInt(Mathf.PI * radius / 0.05f));

        for (int i = 1; i <= curveSteps; i++)
        {
            float angle =
                Mathf.PI * i / curveSteps;

            Vector3 point =
    circleCenter
    - right * (Mathf.Cos(angle) * radius)
    + forward * (Mathf.Sin(angle) * radius);

            points.Add(point);
        }

        return SamplePath(points, spacing);
    }


    private bool ValidatePuzzleStructure()
    {
        int totalLines = 0;
        int blockedLines = 0;
        int playableLines = 0;
        int totalBlockerLinks = 0;
        int maximumBlockersFound = 0;

        foreach (DominoLine line in generatedLines)
        {
            if (line == null)
                continue;

            totalLines++;

            int blockers = 0;

            if (line.blockedByLines != null)
            {
                HashSet<DominoLine> uniqueBlockers =
                    new HashSet<DominoLine>();

                foreach (DominoLine blocker in line.blockedByLines)
                {
                    if (blocker != null &&
                        blocker != line &&
                        generatedLines.Contains(blocker))
                    {
                        uniqueBlockers.Add(blocker);
                    }
                }

                blockers = uniqueBlockers.Count;
            }

            totalBlockerLinks += blockers;

            maximumBlockersFound =
                Mathf.Max(maximumBlockersFound, blockers);

            if (blockers == 0)
            {
                playableLines++;
            }
            else
            {
                blockedLines++;

                if (enforcePuzzleStructure &&
                    (blockers < minBlockersPerLine ||
                     blockers > maxBlockersPerLine))
                {
                    return false;
                }
            }
        }

        if (totalLines == 0)
            return false;

        float actualBlockerChance =
            (float)blockedLines / totalLines;

        if (logPuzzleStructure)
        {
            Debug.Log(
                $"PUZZLE STRUCTURE | " +
                $"Lines={totalLines} | " +
                $"InitiallyPlayable={playableLines} | " +
                $"BlockedLines={blockedLines} | " +
                $"BlockedPercent={actualBlockerChance * 100f:F1}% | " +
                $"BlockerLinks={totalBlockerLinks} | " +
                $"MaxBlockersFound={maximumBlockersFound}");
        }

        if (!enforcePuzzleStructure)
            return true;

        if (playableLines < minInitialPlayableLines ||
            playableLines > maxInitialPlayableLines)
        {
            return false;
        }

        if (Mathf.Abs(
                actualBlockerChance - blockerChance) >
            blockerChanceTolerance)
        {
            return false;
        }

        return true;
    }



    private float CampaignProgress()
    {
        float progress = Mathf.InverseLerp(TutorialLevels, Mathf.Max(TutorialLevels + 2, campaignLength), levelNumber);
        return Mathf.Sqrt(progress);
    }

    private void UpdateDifficultySettings()
    {
        bool tutorial = levelNumber <= TutorialLevels;
        float intro = Mathf.InverseLerp(1, TutorialLevels, levelNumber);
        float t = CampaignProgress();
        difficulty = Mathf.RoundToInt(t * 100f);

        lineLimit = tutorial ? Mathf.RoundToInt(Mathf.Lerp(8, 14, intro))
                             : Mathf.RoundToInt(Mathf.Lerp(14, 40, t));
        minDominoesPerLine = Mathf.RoundToInt(tutorial ? Mathf.Lerp(16, 20, intro) : Mathf.Lerp(20, 30, t));
        maxDominoesPerLine = Mathf.RoundToInt(tutorial ? Mathf.Lerp(36, 50, intro) : Mathf.Lerp(50, 100, t));
        curvedLineChance = tutorial ? Mathf.Lerp(0.42f, 0.50f, intro) : Mathf.Lerp(0.50f, 0.60f, t);
        targetBoardFill = Mathf.Lerp(0.55f, 0.85f, t);
        targetStarterLines = tutorial ? Mathf.RoundToInt(Mathf.Lerp(5, 4, intro)) : Mathf.RoundToInt(Mathf.Lerp(4, 2, t));

        minInitialPlayableLines = targetStarterLines;
        maxInitialPlayableLines = targetStarterLines;

        // BLOCKERS: 1 -> 4
        minBlockersPerLine = 1;

        maxBlockersPerLine =
            t < 0.20f ? 1 :
            t < 0.45f ? 2 :
            t < 0.75f ? 3 : 4;

        // BLOCKED LINE TARGET
        blockerChance = tutorial ? 1f - (float)targetStarterLines / lineLimit : Mathf.Lerp(0.70f, 0.95f, t);

        // MULTI-BLOCKER TARGET
        targetAverageBlockers =
            Mathf.Lerp(1f, 2.8f, t);

        // DEPENDENCY COMPLEXITY
        targetDependencyDepth =
            Mathf.RoundToInt(Mathf.Lerp(3f, 18f, t));

        targetAverageUnlocks =
            Mathf.Lerp(2.5f, 1.2f, t);

        maximumActualDependencyDepth =
            levelNumber < 7 ? 3 : Mathf.RoundToInt(Mathf.Lerp(4f, 22f, t));

        maximumActualBlockersPerLine =
            maxBlockersPerLine;

        Debug.Log(
            $"DIFFICULTY SETTINGS | " +
            $"Level={levelNumber} | " +
            $"Difficulty={difficulty}/100 | " +
            $"Starters={targetStarterLines} | " +
            $"MaxBlockers={maxBlockersPerLine} | " +
            $"AvgBlockerTarget={targetAverageBlockers:F2} | " +
            $"BlockedTarget={blockerChance:P0} | " +
            $"MaxDepth={maximumActualDependencyDepth}");
    }



    private bool ValidateActualDependencyLimits()
    {
        if (enforceActualBlockerLimit)
        {
            foreach (DominoLine line in generatedLines)
            {
                if (line == null)
                    continue;

                HashSet<DominoLine> uniqueBlockers =
                    new HashSet<DominoLine>();

                if (line.blockedByLines != null)
                {
                    foreach (DominoLine blocker
                             in line.blockedByLines)
                    {
                        if (blocker != null &&
                            blocker != line &&
                            generatedLines.Contains(blocker))
                        {
                            uniqueBlockers.Add(blocker);
                        }
                    }
                }

                if (uniqueBlockers.Count >
                    maximumActualBlockersPerLine)
                {
                    rejectedActualBlockerLimit++;

                    if (logDependencyLimitRejections)
                    {
                        Debug.Log(
                            $"ACTUAL BLOCKER LIMIT REJECT | " +
                            $"Line={line.name} | " +
                            $"Actual={uniqueBlockers.Count} | " +
                            $"Maximum={maximumActualBlockersPerLine}");
                    }

                    return false;
                }
            }
        }

        if (enforceActualDependencyDepth)
        {
            PuzzleDifficultyAnalyzer.Result metrics =
                PuzzleDifficultyAnalyzer.Analyze(generatedLines);

            if (metrics.maxDepth >
                maximumActualDependencyDepth)
            {
                rejectedDepthLimit++;

                if (logDependencyLimitRejections)
                {
                    Debug.Log(
                        $"DEPENDENCY DEPTH REJECT | " +
                        $"Actual={metrics.maxDepth} | " +
                        $"Maximum={maximumActualDependencyDepth}");
                }

                return false;
            }
        }

        return true;
    }





    private int GetRequiredBlockersForAttempt(
        int requestedBlockers,
        int attempt,
        int totalCandidates)
    {
        int min = Mathf.Clamp(minBlockersPerLine, 1, 5);
        int max = Mathf.Clamp(maxBlockersPerLine, min, 5);

        int requested = Mathf.Clamp(
            requestedBlockers, min, max);

        if (!relaxBlockerRequirements)
            return requested;

        float progress = attempt /
            (float)Mathf.Max(1, totalCandidates - 1);

        int allowedReduction =
            progress < 0.50f ? 0 :
            progress < 0.85f ? 1 : 2;

        int difficultyMinimum =
            difficulty >= 75 ? 2 : 1;

        return Mathf.Clamp(
            requested - allowedReduction,
            Mathf.Max(min, difficultyMinimum),
            max);
    }



    private int ChooseTargetBlockerCount()
    {
        int min = Mathf.Clamp(minBlockersPerLine, 1, 5);
        int max = Mathf.Clamp(maxBlockersPerLine, min, 5);

        if (min == max)
            return min;

        float t = Mathf.Clamp01(difficulty / 100f);
        float roll = Random.value;

        // Harder levels increasingly request
        // multiple independent blockers.

        if (max >= 4 && roll < Mathf.Lerp(0f, 0.25f, t))
            return 4;

        if (max >= 3 && roll < Mathf.Lerp(0f, 0.60f, t))
            return 3;

        if (max >= 2 && roll < Mathf.Lerp(0.10f, 0.90f, t))
            return 2;

        return 1;
    }





    private Vector3 GetActualDominoFallDirection(
    DominoLine line,
    int index)
    {
        if (line == null ||
            line.dominoes == null ||
            line.dominoes.Count < 2)
        {
            return Vector3.zero;
        }

        int count =
            line.dominoes.Count;

        Domino current =
            line.dominoes[index];

        if (current == null)
            return Vector3.zero;

        Vector3 direction;

        // Normal domino:
        // fall toward its connected next domino.
        if (index < count - 1)
        {
            Domino next =
                line.dominoes[index + 1];

            if (next == null)
                return Vector3.zero;

            direction =
                next.transform.position -
                current.transform.position;
        }
        else
        {
            // Last domino continues in the direction
            // established by the previous domino.
            Domino previous =
                line.dominoes[index - 1];

            if (previous == null)
                return Vector3.zero;

            direction =
                current.transform.position -
                previous.transform.position;
        }

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return Vector3.zero;

        return direction.normalized;
    }



    // =========================================================
    // GROUND SIZE
    // =========================================================


    public Vector2 CalculateGroundSize()
    {
        // Preserve the scene board aspect ratio and never exceed its original footprint.
        float scale = levelNumber <= TutorialLevels
            ? Mathf.Lerp(0.78f, 0.88f, Mathf.InverseLerp(1, TutorialLevels, levelNumber))
            : Mathf.Lerp(0.88f, 1f, CampaignProgress());
        return new Vector2(22f, 16f) * scale;
    }

    // =========================================================
    // GRID DIMENSIONS
    // =========================================================

    private int CalculateColumns()
    {
        if (groundRenderer == null)
            return 2;

        float width = groundRenderer.bounds.size.x;

        float usableWidth = Mathf.Max(
            cellSize,
            width - boardEdgeMargin * 2f
        );

        return Mathf.Max(
            2,
            Mathf.FloorToInt(usableWidth / cellSize) + 1
        );
    }


    private int CalculateRows()
    {
        if (groundRenderer == null)
            return 2;

        float depth = groundRenderer.bounds.size.z;

        float usableDepth = Mathf.Max(
            cellSize,
            depth - boardEdgeMargin * 2f
        );

        return Mathf.Max(
            2,
            Mathf.FloorToInt(usableDepth / cellSize) + 1
        );
    }

    // Saved level numbers can differ from the difficulty used to generate them.
    // Measure all four base corners, including rotated tiles and starter tiles.
    public Vector2 FitLevelGround(Transform root, Vector2 requested)
    {
        var center = groundRenderer.bounds.center;
        var required = Vector2.zero;
        foreach (var box in root.GetComponentsInChildren<BoxCollider>(true))
        {
            var matrix = box.transform.localToWorldMatrix;
            var offset = matrix.MultiplyPoint3x4(box.center) - center;
            var half = box.size * .5f;
            var x = matrix.MultiplyVector(Vector3.right * half.x);
            var z = matrix.MultiplyVector(Vector3.forward * half.z);
            required.x = Mathf.Max(required.x, Mathf.Abs(offset.x) + Mathf.Abs(x.x) + Mathf.Abs(z.x));
            required.y = Mathf.Max(required.y, Mathf.Abs(offset.z) + Mathf.Abs(x.z) + Mathf.Abs(z.z));
        }
        const float clearance = .05f;
        required = (required + Vector2.one * clearance) * 2f;
        if (requested.x <= 0 || requested.y <= 0) return required;
        float scale = Mathf.Max(1f, Mathf.Max(required.x / requested.x, required.y / requested.y));
        return requested * scale;
    }
    public void SetGroundSize(
    Vector2 targetSize)
    {
        ResizeGround(targetSize);

        if (boardFrame != null)
        {
            boardFrame.Resize();
        }
    }


    // =========================================================
    // RESIZE GROUND
    // =========================================================

    private void ResizeGround(
        Vector2 targetSize)
    {
        if (groundTransform == null ||
            groundRenderer == null)
        {
            Debug.LogError(
                "Ground Transform or Ground Renderer is missing."
            );

            return;
        }


        Bounds bounds =
            groundRenderer.bounds;


        float currentWidth =
            bounds.size.x;

        float currentDepth =
            bounds.size.z;


        if (currentWidth <= 0.001f ||
            currentDepth <= 0.001f)
        {
            Debug.LogError(
                "Ground has invalid dimensions."
            );

            return;
        }


        Vector3 scale =
            groundTransform.localScale;


        scale.x *=
            targetSize.x /
            currentWidth;


        scale.z *=
            targetSize.y /
            currentDepth;


        groundTransform.localScale =
            scale;
    }

    private int CalculateEffectiveOccupiedCells(
    int spacingRadius)
    {
        HashSet<Vector2Int> occupied =
            CaptureOccupiedCells();

        HashSet<Vector2Int> effective =
            new HashSet<Vector2Int>();

        int radius = Mathf.Max(0, spacingRadius);

        foreach (Vector2Int cell in occupied)
        {
            for (int dx = -radius; dx <= radius; dx++)
            {
                for (int dy = -radius; dy <= radius; dy++)
                {
                    Vector2Int nearby =
                        new Vector2Int(
                            cell.x + dx,
                            cell.y + dy);

                    if (board.IsInside(nearby))
                        effective.Add(nearby);
                }
            }
        }

        return effective.Count;
    }


    // =========================================================
    // GENERATE BOARD COVERAGE
    // =========================================================


    private void GenerateSegmentedCoverage()
    {

        double coverageStartTime = Time.realtimeSinceStartupAsDouble;
        double guidedCurvedTimeMs = 0;
        double initialCurvedTimeMs = 0;
        double initialStraightTimeMs = 0;
        double occupancyTimeMs = 0;
        int initialCurvedCalls = 0;
        int initialStraightCalls = 0;
        double guidedStraightTimeMs = 0;

        int guidedCurvedCalls = 0;
        int guidedStraightCalls = 0;

        rejectedPhysical = 0;
        rejectedStarterCount = 0;
        rejectedBlockerCount = 0;
        acceptedGuidedCurves = 0;
        acceptedGuidedStraights = 0;
        rejectedDepthLimit = 0;
        rejectedActualBlockerLimit = 0;


        int lineIndex = 0;

        int totalCells = board.Width * board.Height;

        int targetOccupiedCells =
    Mathf.RoundToInt(totalCells * targetBoardFill);

        double initialOccupancyStart =
            Time.realtimeSinceStartupAsDouble;

        int occupiedCells =
            CalculateEffectiveOccupiedCells(
                coverageSpacingRadius);

        occupancyTimeMs += (Time.realtimeSinceStartupAsDouble - initialOccupancyStart) * 1000.0;

        int attempts = 0;

        int candidateLimit =
            generationMode == PuzzleGenerationMode.BlockerAware
                ? Mathf.Min(
                    maxLineGenerationAttempts,
                    blockerAwareCandidateLimit)
                : maxLineGenerationAttempts;

        bool curvedShapesEnabled =
            allowArcLines ||
            allowHalfCircleLines ||
            allowCircleLines ||
            allowSCurveLines ||
            allowUShapeLines ||
            allowStraightHalfCircleLines ||
            allowSpiralLines;

        float targetCurvedRatio =
            curvedShapesEnabled
                ? Mathf.Clamp01(curvedLineChance)
                : 0f;

        // Count accepted lines, not attempted shapes.
        int acceptedCurved = 0;
        int acceptedStraight = 0;

        foreach (DominoLine existing in generatedLines)
        {
            if (existing == null)
                continue;

            if (existing.name.StartsWith("Generated_Curve_"))
                acceptedCurved++;
            else
                acceptedStraight++;
        }

        const int curvedFailureFallbackThreshold = 4;
        int consecutiveCurvedFailures = 0;
        int curvePhaseAttempts = 0;
        bool curvePhaseComplete = !generateCurvesFirst || !curvedShapesEnabled || targetCurvedRatio <= 0f;

        // Reserve attempts for straight-line filling.
        int curvedBudget = Mathf.Min(
            Mathf.Max(0, curveFirstAttemptBudget),
            Mathf.Max(0, candidateLimit - Mathf.Max(10, candidateLimit / 3)));

        while (generatedLines.Count < lineLimit &&
               occupiedCells < targetOccupiedCells &&
               attempts < candidateLimit &&
               !GenerationTimeExpired())
        {
            attempts++;

            int acceptedTotal = acceptedCurved + acceptedStraight;
            float curvedDeficit = targetCurvedRatio * (acceptedTotal + 1) - acceptedCurved;

            bool preferCurved;
            if (generateCurvesFirst)
            {
                preferCurved = !curvePhaseComplete;
                if (preferCurved)
                {
                    curvePhaseAttempts++;
                    // Current attempt is the last curved attempt when the budget is reached.
                    if (curvePhaseAttempts >= curvedBudget)
                        curvePhaseComplete = true;
                }
            }
            else
            {
                preferCurved = curvedShapesEnabled && targetCurvedRatio > 0f &&
                    (curvedDeficit >= 0.5f ||
                     (curvedDeficit > 0f && Random.value < curvedDeficit));
            }

            // Strict phases: never place a straight during the curved phase.
            bool allowStraightFallback = generateCurvesFirst
                ? false
                : !preferCurved ||
                  consecutiveCurvedFailures >= curvedFailureFallbackThreshold;

            // =====================================================
            // BLOCKER-AWARE GUIDED GENERATION
            // =====================================================

            if (generationMode == PuzzleGenerationMode.BlockerAware &&
                CountInitiallyPlayableLines() >= targetStarterLines)
            {
                bool guidedAccepted = false;
                bool acceptedWasCurved = false;

                if (preferCurved)
                {
                    double startTime = Time.realtimeSinceStartupAsDouble;

                    guidedAccepted =
                        TryGenerateGuidedCurvedBlockedLine(lineIndex);

                    guidedCurvedTimeMs +=
                        (Time.realtimeSinceStartupAsDouble - startTime) * 1000.0;

                    guidedCurvedCalls++;

                    if (guidedAccepted)
                    {
                        acceptedWasCurved = true;
                    }
                    else
                    {
                        consecutiveCurvedFailures++;
                    }

                    if (!guidedAccepted &&
                        allowStraightFallback &&
                        !GenerationTimeExpired())
                    {
                        double straightStart = Time.realtimeSinceStartupAsDouble;
                        guidedAccepted = TryGenerateGuidedBlockedLine(lineIndex);
                        guidedStraightTimeMs +=
                            (Time.realtimeSinceStartupAsDouble - straightStart) * 1000.0;
                        guidedStraightCalls++;
                    }
                }
                else
                {
                    double straightStart = Time.realtimeSinceStartupAsDouble;
                    guidedAccepted = TryGenerateGuidedBlockedLine(lineIndex);
                    guidedStraightTimeMs +=
                        (Time.realtimeSinceStartupAsDouble - straightStart) * 1000.0;
                    guidedStraightCalls++;
                }

                if (guidedAccepted)
                {
                    if (acceptedWasCurved)
                    {
                        acceptedCurved++;
                        consecutiveCurvedFailures = 0;
                    }
                    else
                    {
                        acceptedStraight++;

                        // After a straight fallback, retry
                        // curved placement on the next attempt.
                        if (preferCurved)
                            consecutiveCurvedFailures = 0;
                    }

                    lineIndex++;

                    double guidedOccupancyStart = Time.realtimeSinceStartupAsDouble;
                    occupiedCells =
    CalculateEffectiveOccupiedCells(
        coverageSpacingRadius);
                    occupancyTimeMs += (Time.realtimeSinceStartupAsDouble - guidedOccupancyStart) * 1000.0;
                }

                // Never fall back to an unblocked random line
                // after reaching the starter limit.
                continue;
            }

            // =====================================================
            // INITIAL GENERATION: CURVED PATH
            // =====================================================

            if (preferCurved)
            {
                double initialCurveStart = Time.realtimeSinceStartupAsDouble;
                initialCurvedCalls++;
                PathShape shape = GetRandomPathShape();
                if (levelNumber <= TutorialLevels && acceptedCurved < 2 &&
                    allowSpiralLines && allowSCurveLines && consecutiveCurvedFailures < 4)
                    shape = (levelNumber + acceptedCurved) % 2 == 1 ? PathShape.Spiral : PathShape.SCurve;

                CurvedPath curvedPath =
                    TryCreateCurvedPath(shape);

                bool curvedAccepted = false;

                if (curvedPath != null &&
                    curvedPath.positions != null &&
                    curvedPath.positions.Count >= 2 &&
                    IsCurvedCandidateEndSafe(curvedPath) &&
                    HasEnoughCurvedPhysicalClearance(curvedPath) &&
                    HasSafeCurvedFallCorridors(curvedPath) &&
                    HasSafeInternalCurvedFallCorridors(curvedPath) &&
                    HasSafeCurvedSweepAgainstOtherLines(curvedPath))
                {
                    HashSet<Vector2Int> occupiedBefore =
                        CaptureOccupiedCells();

                    DominoLine curvedLine =
                        CreateCurvedProceduralLine(
                            curvedPath,
                            lineIndex, shape);

                    if (curvedLine != null)
                    {
                        curvedAccepted =
                            TryAcceptGeneratedLine(
                                curvedLine,
                                occupiedBefore);
                    }
                }

                initialCurvedTimeMs +=
                    (Time.realtimeSinceStartupAsDouble - initialCurveStart) * 1000.0;

                if (curvedAccepted)
                {
                    acceptedCurved++;
                    consecutiveCurvedFailures = 0;

                    lineIndex++;

                    double curvedOccupancyStart = Time.realtimeSinceStartupAsDouble;
                    occupiedCells =
    CalculateEffectiveOccupiedCells(
        coverageSpacingRadius);
                    occupancyTimeMs += (Time.realtimeSinceStartupAsDouble - curvedOccupancyStart) * 1000.0;

                    continue;
                }

                consecutiveCurvedFailures++;

                // Do not immediately replace every failed
                // curved attempt with a straight line.
                if (!allowStraightFallback)
                    continue;
            }

            // =====================================================
            // INITIAL GENERATION: STRAIGHT PATH
            // =====================================================

            double initialStraightStart = Time.realtimeSinceStartupAsDouble;
            initialStraightCalls++;
            try
            {
                LineDirection lineDirection =
                    GetRandomLineDirection();

                Vector2Int step =
                    GetDirectionStep(lineDirection);

                int desiredLength =
                    Random.Range(
                        minDominoesPerLine,
                        maxDominoesPerLine + 1);

                if (!TryGetRandomStartCell(
                        out Vector2Int startCell))
                {
                    continue;
                }

                List<Vector2Int> path =
                    TryCreateStraightPath(
                        startCell,
                        step,
                        desiredLength);

                if (path == null ||
                    path.Count < 2)
                {
                    continue;
                }

                if (!IsCandidateEndSafe(path))
                    continue;

                HashSet<Vector2Int> straightOccupiedBefore =
                    CaptureOccupiedCells();

                DominoLine line =
                    CreateProceduralLine(
                        path,
                        lineIndex);

                if (line == null)
                    continue;

                if (!TryAcceptGeneratedLine(
                        line,
                        straightOccupiedBefore))
                {
                    continue;
                }

                acceptedStraight++;

                // A successful straight line should not
                // prevent future curved attempts.
                consecutiveCurvedFailures = 0;

                lineIndex++;

                double straightOccupancyStart = Time.realtimeSinceStartupAsDouble;
                occupiedCells =
    CalculateEffectiveOccupiedCells(
        coverageSpacingRadius);
                occupancyTimeMs += (Time.realtimeSinceStartupAsDouble - straightOccupancyStart) * 1000.0;
            }
            finally
            {
                initialStraightTimeMs +=
                    (Time.realtimeSinceStartupAsDouble - initialStraightStart) * 1000.0;
            }
        }

        // =====================================================
        // FINAL REPORT
        // =====================================================

        double finalOccupancyStart = Time.realtimeSinceStartupAsDouble;
        occupiedCells =
    CalculateEffectiveOccupiedCells(
        coverageSpacingRadius);
        occupancyTimeMs += (Time.realtimeSinceStartupAsDouble - finalOccupancyStart) * 1000.0;

        float fillPercent =
            100f * occupiedCells /
            Mathf.Max(1, totalCells);

        int totalAccepted =
            acceptedCurved + acceptedStraight;

        float actualCurvedPercent =
            totalAccepted > 0
                ? 100f * acceptedCurved / totalAccepted
                : 0f;

        string stopReason =
            occupiedCells >= targetOccupiedCells
                ? "Target reached"
                : GenerationTimeExpired()
                    ? "Time limit"
                    : attempts >= candidateLimit
                        ? "Candidate limit"
                        : "Unknown";

        int rawOccupiedCells =
     board.GetOccupiedCells().Count;

        float rawCoverage =
            100f * rawOccupiedCells /
            Mathf.Max(1, totalCells);

        Debug.Log(
            $"BOARD COVERAGE | " +
            $"Target={targetBoardFill * 100f:F1}% | " +
            $"Effective={fillPercent:F1}% | " +
            $"Raw={rawCoverage:F1}% | " +
            $"EffectiveCells={occupiedCells}/{totalCells} | " +
            $"RawCells={rawOccupiedCells}/{totalCells} | " +
            $"SpacingRadius={coverageSpacingRadius} | " +
            $"Lines={generatedLines.Count} | " +
            $"Attempts={attempts}/{candidateLimit} | " +
            $"Stopped={stopReason}");

        Debug.Log(
            $"SHAPE DISTRIBUTION | " +
            $"TargetCurved={targetCurvedRatio * 100f:F1}% | " +
            $"ActualCurved={actualCurvedPercent:F1}% | " +
            $"Curved={acceptedCurved} | " +
            $"Straight={acceptedStraight} | " +
            $"Total={totalAccepted}");



        Debug.Log(
            $"GENERATION PERFORMANCE | " +
            $"GuidedCurvedCalls={guidedCurvedCalls} | " +
            $"GuidedCurvedTotal={guidedCurvedTimeMs:F0}ms | " +
            $"GuidedCurvedAvg={guidedCurvedTimeMs / (guidedCurvedCalls > 0 ? guidedCurvedCalls : 1):F1}ms | " +
            $"GuidedStraightCalls={guidedStraightCalls} | " +
            $"GuidedStraightTotal={guidedStraightTimeMs:F0}ms | " +
            $"GuidedStraightAvg={guidedStraightTimeMs / (guidedStraightCalls > 0 ? guidedStraightCalls : 1):F1}ms | " +
            $"InitialCurvedCalls={initialCurvedCalls} | " +
            $"InitialCurvedTotal={initialCurvedTimeMs:F0}ms | " +
            $"InitialStraightCalls={initialStraightCalls} | " +
            $"InitialStraightTotal={initialStraightTimeMs:F0}ms | " +
            $"OccupancyTotal={occupancyTimeMs:F0}ms");

        Debug.Log(
            $"DEPENDENCY LIMIT DIAGNOSTICS | " +
            $"RejectedDepth={rejectedDepthLimit} | " +
            $"RejectedActualBlockers={rejectedActualBlockerLimit} | " +
            $"MaxAllowedDepth={maximumActualDependencyDepth} | " +
            $"MaxAllowedBlockers={maximumActualBlockersPerLine}");

        double coverageElapsedMs =
    (Time.realtimeSinceStartupAsDouble -
     coverageStartTime) * 1000.0;

        double measuredMs =
            guidedCurvedTimeMs +
            guidedStraightTimeMs;

        Debug.Log(
            $"COVERAGE TIME BREAKDOWN | " +
            $"Total={coverageElapsedMs:F0}ms | " +
            $"Guided={measuredMs:F0}ms | " +
            $"Other={coverageElapsedMs - measuredMs:F0}ms | " +
            $"GenerationTimeExpired={GenerationTimeExpired()}"
        );

    }

    // Add these helpers only if they do not already exist in your class.
    private float CalculateTotalTurningDegrees(List<Vector3> positions)
    {
        if (positions == null || positions.Count < 3) return 0f;
        float total = 0f;
        for (int i = 1; i < positions.Count - 1; i++)
        {
            Vector3 a = positions[i] - positions[i - 1];
            Vector3 b = positions[i + 1] - positions[i];
            a.y = 0f;
            b.y = 0f;
            if (a.sqrMagnitude > 0.000001f && b.sqrMagnitude > 0.000001f)
                total += Vector3.Angle(a, b);
        }
        return total;
    }

    private List<Vector3> CreateSpiral(Vector3 center, float startRadius,
        float endRadius, float turns, float startAngle, float spacing)
    {
        var points = new List<Vector3>();
        int steps = Mathf.Max(200, Mathf.CeilToInt(Mathf.Abs(turns) * 180f));
        for (int i = 0; i <= steps; i++)
        {
            float t = i / (float)steps;
            float angle = startAngle + t * turns * Mathf.PI * 2f;
            float radius = Mathf.Lerp(startRadius, endRadius, t);
            points.Add(center + new Vector3(Mathf.Cos(angle) * radius,
                0f, Mathf.Sin(angle) * radius));
        }
        return SamplePath(points, spacing);
    }

    private float DistancePointToSegmentXZ(
    Vector3 point,
    Vector3 start,
    Vector3 end)
    {
        point.y = 0f;
        start.y = 0f;
        end.y = 0f;

        Vector3 segment = end - start;

        float lengthSqr =
            segment.sqrMagnitude;

        if (lengthSqr < 0.0001f)
        {
            return Vector3.Distance(
                point,
                start
            );
        }

        float t =
            Vector3.Dot(
                point - start,
                segment
            ) / lengthSqr;

        t = Mathf.Clamp01(t);

        Vector3 closest =
            start +
            segment * t;

        return Vector3.Distance(
            point,
            closest
        );
    }

    private bool IsCandidateEndSafe(
    List<Vector2Int> candidatePath)
    {
        if (!TryGetCandidateFallArea(
                candidatePath,
                out DominoFallArea candidateArea))
        {
            return false;
        }

        foreach (DominoLine existingLine in generatedLines)
        {
            if (existingLine == null)
                continue;

            if (!TryGetExistingLineFallArea(
                    existingLine,
                    out DominoFallArea existingArea))
            {
                continue;
            }

            // =====================================================
            // ONLY CARE ABOUT ENDS THAT FACE EACH OTHER
            // =====================================================

            if (!AreEndsFacingEachOther(
                    candidateArea,
                    existingArea))
            {
                continue;
            }

            // =====================================================
            // DISTANCE BETWEEN THE TWO LAST DOMINOES
            // =====================================================

            Vector3 candidateLast =
                candidateArea.start;

            Vector3 existingLast =
                existingArea.start;

            candidateLast.y = 0f;
            existingLast.y = 0f;

            float distance =
                Vector3.Distance(
                    candidateLast,
                    existingLast);

            // =====================================================
            // HOW FAR EACH DOMINO CAN FALL
            // =====================================================

            float candidateReach =
                Vector3.Distance(
                    candidateArea.start,
                    candidateArea.end);

            float existingReach =
                Vector3.Distance(
                    existingArea.start,
                    existingArea.end);

            // Small safety margin.
            float safetyMargin = 0.03f;

            float requiredDistance =
                candidateReach +
                existingReach +
                safetyMargin;

            // =====================================================
            // NOT ENOUGH ROOM FOR BOTH TO FALL
            // =====================================================

            if (distance < requiredDistance)
            {
                return false;
            }
        }

        return true;
    }

    private bool ValidateCurrentPartialLevel()
    {
        foreach (DominoLine line in generatedLines)
        {
            if (line != null)
                line.AutoConnect();
        }

        blockingCalculator.CalculateBlocking(generatedLines, blockerPairs);

        if (!validator.IsLevelSolvable(generatedLines))
            return false;

        return ValidatePlayableFallOrder();
    }


    private int CountInitiallyPlayableLines()
    {
        int count = 0;

        foreach (DominoLine line in generatedLines)
        {
            if (line == null)
                continue;

            bool blocked = false;

            if (line.blockedByLines != null)
            {
                foreach (DominoLine blocker in line.blockedByLines)
                {
                    if (blocker != null &&
                        blocker != line &&
                        generatedLines.Contains(blocker))
                    {
                        blocked = true;
                        break;
                    }
                }
            }

            if (!blocked)
                count++;
        }

        return count;
    }



    private bool TryAcceptGeneratedLine(
        DominoLine candidate,
        HashSet<Vector2Int> occupiedBefore,
        bool requireRealBlocker = false,
        int desiredBlockers = 1)
    {
        if (candidate == null)
            return false;

        generatedLines.Add(candidate);

        // Keep existing physics, dependency and
        // solvability validation.
        bool physicallyValid = ValidateCurrentPartialLevel();

        bool structureValid = true;

        if (physicallyValid &&
            generationMode == PuzzleGenerationMode.BlockerAware)
        {
            int playableCount = CountInitiallyPlayableLines();

            if (playableCount > targetStarterLines)
            {
                structureValid = false;

                if (logBlockerAwareRejections)
                {
                    Debug.Log(
                        $"BLOCKER AWARE REJECT | " +
                        $"Candidate={candidate.name} | " +
                        $"Playable={playableCount} | " +
                        $"Maximum={targetStarterLines}");
                }
            }
        }

        bool blockerValid = true;
        int actualBlockers = 0;

        if (physicallyValid && requireRealBlocker)
        {
            HashSet<DominoLine> uniqueBlockers =
                new HashSet<DominoLine>();

            if (candidate.blockedByLines != null)
            {
                foreach (DominoLine blocker in candidate.blockedByLines)
                {
                    if (blocker != null &&
                        blocker != candidate &&
                        generatedLines.Contains(blocker))
                    {
                        uniqueBlockers.Add(blocker);
                    }
                }
            }

            actualBlockers = uniqueBlockers.Count;

            int required = Mathf.Clamp(
                desiredBlockers,
                minBlockersPerLine,
                maxBlockersPerLine);

            blockerValid =
                actualBlockers >= required &&
                actualBlockers <= maxBlockersPerLine;

            if (!blockerValid)
            {
                string reason;

                if (actualBlockers == 0)
                {
                    reason = "ZERO BLOCKERS";
                }
                else if (actualBlockers < minBlockersPerLine)
                {
                    reason = "BELOW MINIMUM";
                }
                else if (actualBlockers < required)
                {
                    reason = "BELOW REQUESTED";
                }
                else if (actualBlockers > maxBlockersPerLine)
                {
                    reason = "ABOVE MAXIMUM";
                }
                else
                {
                    reason = "UNKNOWN";
                }

                if (logGenerationDiagnostics)
                {
                    Debug.Log(
                        $"BLOCKER REJECT | " +
                        $"Reason={reason} | " +
                        $"Line={candidate.name} | " +
                        $"Actual={actualBlockers} | " +
                        $"Requested={desiredBlockers} | " +
                        $"Required={required} | " +
                        $"Min={minBlockersPerLine} | " +
                        $"Max={maxBlockersPerLine}");
                }
            }
        }
        bool dependencyLimitsValid = true;

        if (physicallyValid && structureValid && blockerValid)
        {
            dependencyLimitsValid =
                ValidateActualDependencyLimits();
        }

        if (physicallyValid && structureValid && blockerValid && dependencyLimitsValid)
        {
            guidedStraightScores.Clear();

            if (logGuidedPlacement && requireRealBlocker)
            {
                Debug.Log(
                    $"GUIDED LINE ACCEPTED | " +
                    $"Line={candidate.name} | " +
                    $"Requested={desiredBlockers} | " +
                    $"Actual={actualBlockers}");
            }
            if (requireRealBlocker)
            {
                if (candidate.name.StartsWith("Generated_Curve_"))
                    acceptedGuidedCurves++;
                else
                    acceptedGuidedStraights++;
            }

            return true;
        }

        if (!physicallyValid)
        {
            rejectedPhysical++;
        }
        else if (!structureValid)
        {
            rejectedStarterCount++;
        }
        else if (!blockerValid)
        {
            rejectedBlockerCount++;
        }
        else if (!dependencyLimitsValid)
        {
            // Already counted by ValidateActualDependencyLimits().
        }

        // Reject only this candidate.
        generatedLines.Remove(candidate);
        foreach (DominoLine accepted in generatedLines)
        {
            blockerPairs.Remove((candidate, accepted));
            blockerPairs.Remove((accepted, candidate));
        }

        // Restore only occupancy introduced by the rejected candidate.
        List<Vector2Int> cellsToFree = new List<Vector2Int>();

        foreach (Vector2Int cell in board.GetOccupiedCells())
        {
            if (!occupiedBefore.Contains(cell))
                cellsToFree.Add(cell);
        }

        foreach (Vector2Int cell in cellsToFree)
        {
            board.Free(cell);
        }

        int removedDominoes = candidate.dominoes != null
            ? candidate.dominoes.Count
            : candidate.GetComponentsInChildren<Domino>().Length;

        generatedDominoCount = Mathf.Max(
            0, generatedDominoCount - removedDominoes);

        generatedLineCount = Mathf.Max(
            0, generatedLineCount - 1);

        // Remove rejected geometry from physics.
        candidate.gameObject.SetActive(false);

#if UNITY_EDITOR
        if (!Application.isPlaying)
            DestroyImmediate(candidate.gameObject);
        else
            Destroy(candidate.gameObject);
#else
    Destroy(candidate.gameObject);
#endif

        // Restore the dependency graph using the accepted lines' cached results.
        blockingCalculator.CalculateBlocking(generatedLines, blockerPairs);

        if (logGenerationDiagnostics)
        {
            Debug.Log(
                $"GENERATION DIAGNOSTICS | " +
                $"RejectedPhysical={rejectedPhysical} | " +
                $"RejectedStarters={rejectedStarterCount} | " +
                $"RejectedBlockers={rejectedBlockerCount} | " +
                $"AcceptedGuidedCurves={acceptedGuidedCurves} | " +
                $"AcceptedGuidedStraights={acceptedGuidedStraights}");
        }

        return false;

    }



    private HashSet<Vector2Int> CaptureOccupiedCells()
    {
        return new HashSet<Vector2Int>(
            board.GetOccupiedCells());
    }

    private LineDirection GetRandomLineDirection()
    {
        List<LineDirection> available =
            new List<LineDirection>();

        if (allowHorizontalLines)
        {
            available.Add(
                LineDirection.LeftToRight
            );

            available.Add(
                LineDirection.RightToLeft
            );
        }

        if (allowVerticalLines)
        {
            available.Add(
                LineDirection.BottomToTop
            );

            available.Add(
                LineDirection.TopToBottom
            );
        }

        if (allowDiagonalLines)
        {
            available.Add(
                LineDirection.BottomLeftToTopRight
            );

            available.Add(
                LineDirection.TopRightToBottomLeft
            );

            available.Add(
                LineDirection.TopLeftToBottomRight
            );

            available.Add(
                LineDirection.BottomRightToTopLeft
            );
        }

        if (available.Count == 0)
        {
            return LineDirection.LeftToRight;
        }

        return available[
            Random.Range(
                0,
                available.Count
            )
        ];
    }



    private PathShape GetRandomPathShape()
    {
        List<PathShape> available =
            new List<PathShape>();

        int level = Mathf.Max(1, levelNumber);

        if (allowArcLines)
            available.Add(PathShape.Arc);

        // Level 20: Half Circle
        if (level >= 20 && allowHalfCircleLines)
            available.Add(PathShape.HalfCircle);

        // Level 30: Circle
        if (level >= 30 && allowCircleLines)
            available.Add(PathShape.Circle);

        if (allowSCurveLines)
            available.Add(PathShape.SCurve);

        // Level 50: U Shape
        if (level >= 50 && allowUShapeLines)
            available.Add(PathShape.UShape);

        // Level 60: Straight + Half Circle
        if (level >= 60 && allowStraightHalfCircleLines)
            available.Add(PathShape.StraightHalfCircle);

        if (allowSpiralLines)
        {
            available.Add(PathShape.Spiral);
        }

        if (available.Count == 0)
            return PathShape.Straight;

        return available[
            Random.Range(0, available.Count)
        ];
    }


    private class CurvedPath
    {
        public List<Vector3> positions =
            new List<Vector3>();

        public List<Vector3> directions =
            new List<Vector3>();

        public List<Vector2Int> occupiedCells =
            new List<Vector2Int>();
    }


    private CurvedPath TryCreateCompoundPath(PathShape shape)
    {
        if (board == null)
            return null;

        // Enable temporarily to see why candidates fail.
        bool logRejections = false;

        // Try several different positions and rotations
        // before giving up on the shape.
        const int maxAttempts = 60;

        float spacing = Mathf.Max(0.05f, dominoSpacing);
        float minDistance = spacing * 0.98f;

        for (int attempt = 0; attempt < maxAttempts; attempt++)
        {
            // -----------------------------------------
            // 1. Random starting position
            // -----------------------------------------

            Vector2Int startCell = new Vector2Int(
                Random.Range(0, board.Width),
                Random.Range(0, board.Height)
            );

            Vector3 start = board.CellToWorld(startCell);

            float angle = Random.Range(0f, 360f);

            // Keep the first sampled spiral variant for each cell within this attempt.
            if (shape == PathShape.Spiral)
            {
                if (spiralPaths.TryGetValue(startCell, out CurvedPath cached))
                {
                    if (cached == null)
                        continue;

                    bool clear = true;
                    foreach (Vector2Int cell in cached.occupiedCells)
                    {
                        if (IsCellClearFromOtherLines(cell, segmentGapCells))
                            continue;

                        clear = false;
                        break;
                    }

                    if (clear)
                        return cached;

                    // Accepted lines only add occupancy within this attempt.
                    spiralPaths[startCell] = null;
                    continue;
                }

                spiralPaths.Add(startCell, null);
            }

            Vector3 forward = new Vector3(
                Mathf.Cos(angle * Mathf.Deg2Rad),
                0f,
                Mathf.Sin(angle * Mathf.Deg2Rad)
            ).normalized;

            // -----------------------------------------
            // 2. Generate original shape
            // -----------------------------------------

            List<Vector3> rawPositions = null;


            switch (shape)
            {
                case PathShape.SCurve:
                    float length = (Mathf.Max(minDominoesPerLine, minimumSCurveDominoes) - 1)
                        * spacing * Random.Range(1.0f, 1.55f);
                    // The cubic's maximum slope is 1.5 times width / length.
                    float bend = Random.Range(26f, 56f) * Mathf.Deg2Rad;
                    float width = length * Mathf.Tan(bend) / 1.5f;
                    rawPositions = CreateSCurve(start, forward, length,
                        Random.value < 0.5f ? width : -width, spacing * 0.25f);
                    break;

                case PathShape.UShape:
                    rawPositions = CreateUShape(
                        start,
                        forward,
                        Random.Range(1.0f, 1.8f),
                        Random.Range(0.65f, 1.05f),
                        spacing * 0.25f
                    );
                    break;

                case PathShape.StraightHalfCircle:
                    rawPositions = CreateStraightHalfCircle(
                        start,
                        forward,
                        1.5f,
                        1.0f,
                        spacing * 0.25f
                    );
                    break;

                case PathShape.Spiral:
                    rawPositions = CreateSpiral(
                        start,
                        spacing * Random.Range(3f, 4.5f),
                        spacing * Random.Range(9f, 13f),
                        Random.Range(1.05f, 1.8f) * (Random.value < 0.5f ? -1f : 1f),
                        angle * Mathf.Deg2Rad,
                        spacing * 0.20f);
                    break;

                default:
                    return null;
            }


            if (rawPositions == null ||
                rawPositions.Count < 2)
            {
                if (logRejections)
                    Debug.Log(
                        $"COMPOUND {shape}: No raw path"
                    );

                continue;
            }

            // -----------------------------------------
            // 3. Resample using actual world distance
            // -----------------------------------------

            if (!IsCellClearFromOtherLines(board.WorldToCell(rawPositions[0]), segmentGapCells))
                continue;

            List<Vector3> positions =
                new List<Vector3>();

            positions.Add(rawPositions[0]);
            bool fitsBoard = true;

            Vector3 lastPlaced = rawPositions[0];

            // Find the next point exactly one domino
            // spacing away from the previous domino.
            for (int i = 1; i < rawPositions.Count && fitsBoard; i++)
            {
                Vector3 a = rawPositions[i - 1];
                Vector3 b = rawPositions[i];

                Vector3 segment = b - a;
                segment.y = 0f;

                float segmentLength = segment.magnitude;

                if (segmentLength < 0.00001f)
                    continue;

                Vector3 direction =
                    segment / segmentLength;

                float traveled = 0f;

                // A single segment may contain
                // more than one domino position.
                while (traveled < segmentLength - 0.00001f)
                {
                    Vector3 remainingStart =
                        a + direction * traveled;

                    Vector3 offset =
                        remainingStart - lastPlaced;

                    offset.y = 0f;

                    // Solve:
                    // |offset + direction * t| = spacing
                    float projection =
                        Vector3.Dot(offset, direction);

                    float c =
                        offset.sqrMagnitude -
                        spacing * spacing;

                    float discriminant =
                        projection * projection - c;

                    if (discriminant < 0f)
                        break;

                    float root =
                        Mathf.Sqrt(discriminant);

                    float t1 = -projection - root;
                    float t2 = -projection + root;

                    float step = float.PositiveInfinity;

                    if (t1 > 0.0001f)
                        step = t1;

                    if (t2 > 0.0001f && t2 < step)
                        step = t2;

                    if (float.IsInfinity(step))
                        break;

                    if (traveled + step >
                        segmentLength + 0.00001f)
                        break;

                    traveled += step;

                    Vector3 next =
                        a + direction * traveled;

                    next.y = lastPlaced.y;

                    // These are the same sampled positions checked below. A blocked
                    // point already invalidates the shape, so stop resampling it.
                    if (!IsCellClearFromOtherLines(board.WorldToCell(next), segmentGapCells))
                    {
                        fitsBoard = false;
                        break;
                    }

                    positions.Add(next);

                    lastPlaced = next;
                }
            }

            if (!fitsBoard)
                continue;

            int requiredCount = minDominoesPerLine;

            switch (shape)
            {
                case PathShape.SCurve:
                    requiredCount = Mathf.Max(
                        requiredCount, minimumSCurveDominoes);
                    break;

                case PathShape.UShape:
                    requiredCount = Mathf.Max(
                        requiredCount, minimumUShapeDominoes);
                    break;

                case PathShape.Spiral:
                    requiredCount = Mathf.Max(
                        requiredCount, minimumSpiralDominoes);
                    break;
            }

            if (positions.Count < requiredCount)
            {
                if (logRejections)
                    Debug.Log($"COMPOUND {shape}: Too few dominoes {positions.Count}/{requiredCount}");
                continue;
            }

            if ((shape == PathShape.SCurve || shape == PathShape.UShape) &&
                CalculateTotalTurningDegrees(positions) < minimumShapeTurnDegrees)
            {
                if (logRejections)
                    Debug.Log($"COMPOUND {shape}: Insufficient turn");
                continue;
            }

            // -----------------------------------------
            // 4. Build candidate
            // -----------------------------------------

            CurvedPath result = new CurvedPath();

            HashSet<Vector2Int> checkedCells =
                new HashSet<Vector2Int>();

            bool valid = true;
            string rejectReason = "";

            for (int i = 0; i < positions.Count; i++)
            {
                Vector3 position = positions[i];

                // Actual center-to-center spacing.
                if (i > 0)
                {
                    float distance =
                        Vector3.Distance(
                            positions[i - 1],
                            position
                        );

                    if (distance < minDistance)
                    {
                        valid = false;
                        rejectReason = "Domino spacing";
                        break;
                    }
                }

                // -------------------------------------
                // Calculate direction
                // -------------------------------------

                Vector3 direction;

                if (i < positions.Count - 1)
                {
                    direction =
                        positions[i + 1] - position;
                }
                else
                {
                    direction =
                        position - positions[i - 1];
                }

                direction.y = 0f;

                if (direction.sqrMagnitude < 0.000001f)
                {
                    valid = false;
                    rejectReason = "Invalid direction";
                    break;
                }

                direction.Normalize();

                // -------------------------------------
                // Check board
                // -------------------------------------

                Vector2Int cell =
                    board.WorldToCell(position);

                if (!board.IsInside(cell))
                {
                    valid = false;
                    rejectReason = "Outside board";
                    break;
                }

                // -------------------------------------
                // Check existing lines
                // -------------------------------------

                if (checkedCells.Add(cell))
                {
                    if (!IsCellClearFromOtherLines(
                            cell,
                            segmentGapCells))
                    {
                        valid = false;
                        rejectReason = "Existing line clearance";
                        break;
                    }

                    result.occupiedCells.Add(cell);
                }

                result.positions.Add(position);
                result.directions.Add(direction);
            }

            if (!valid)
            {
                if (logRejections)
                    Debug.Log(
                        $"COMPOUND {shape}: {rejectReason}"
                    );

                continue;
            }

            // -----------------------------------------
            // 5. Check internal self-overlap
            // -----------------------------------------

            for (int i = 0; i < positions.Count && valid; i++)
            {
                for (int j = i + 2;
                     j < positions.Count;
                     j++)
                {
                    float distance =
                        Vector3.Distance(
                            positions[i],
                            positions[j]
                        );

                    if (distance < minDistance)
                    {
                        valid = false;
                        rejectReason = "Self overlap";
                        break;
                    }
                }
            }

            if (!valid)
            {
                if (logRejections)
                    Debug.Log(
                        $"COMPOUND {shape}: {rejectReason}"
                    );

                continue;
            }

            // -----------------------------------------
            // 6. Successful candidate
            // -----------------------------------------

            if (logRejections)
            {
                Debug.Log(
                    $"COMPOUND ACCEPTED: {shape} | " +
                    $"Dominoes: {result.positions.Count} | " +
                    $"Attempt: {attempt + 1}"
                );
            }

            if (shape == PathShape.Spiral)
                spiralPaths[startCell] = result;

            return result;
        }

        if (logRejections)
        {
            Debug.LogWarning(
                $"COMPOUND FAILED: {shape} | " +
                $"No valid placement after {maxAttempts} attempts"
            );
        }

        return null;
    }


    private CurvedPath TryCreateCurvedPath(
    PathShape shape)
    {

        // Handle the two new shapes separately.
        if (shape == PathShape.SCurve ||
    shape == PathShape.UShape ||
    shape == PathShape.StraightHalfCircle ||
    shape == PathShape.Spiral)
        {
            return TryCreateCompoundPath(shape);
        }
        // Radius is selected in grid-cell units,
        // then converted to actual world-space distance.
        int radiusCells =
            Random.Range(
                minCurveRadius,
                maxCurveRadius + 1);

        float radius =
            radiusCells * cellSize;

        // ---------------------------------------------
        // SELECT SWEEP
        // ---------------------------------------------

        float sweepDegrees;

        switch (shape)
        {
            case PathShape.Arc:
                sweepDegrees =
                    Random.Range(70f, 140f);
                break;

            case PathShape.HalfCircle:
                sweepDegrees = 180f;
                break;

            case PathShape.Circle:
                sweepDegrees = 360f;
                break;

            default:
                return null;
        }

        // Random clockwise/counter-clockwise.
        float directionSign =
            Random.value < 0.5f
                ? -1f
                : 1f;

        sweepDegrees *= directionSign;

        float startAngle =
            Random.Range(0f, 360f);

        // ---------------------------------------------
        // NUMBER OF DOMINOES
        // Keep curved domino spacing consistent.
        // ---------------------------------------------

        float totalAngleRadians =
            Mathf.Abs(sweepDegrees) *
            Mathf.Deg2Rad;

        // We want approximately the same world-space
        // distance between neighboring domino CENTERS
        // as straight lines use: cellSize.
        //
        // For a circle:
        // chord = 2 * radius * sin(angleStep / 2)
        //
        // Solve for angleStep using desired chord = cellSize.
        float ratio =
     Mathf.Clamp(
         dominoSpacing / (2f * radius),
         0f,
         0.9999f
     );

        float angleStepRadians =
            2f * Mathf.Asin(ratio);

        if (angleStepRadians <= 0.0001f)
            return null;

        int dominoCount;

        if (shape == PathShape.Circle)
        {
            // Floor ensures that the spacing between
            // neighboring dominoes is never smaller
            // than the requested dominoSpacing.

            dominoCount = Mathf.FloorToInt(
                (Mathf.PI * 2f) /
                angleStepRadians
            );

            // Reject circles too small to fit the
            // minimum number of dominoes.
            // Do NOT force additional dominoes into them.

            if (dominoCount < minDominoesPerLine)
                return null;
        }
        else
        {
            // Arc / half-circle includes BOTH ends.
            int intervals = Mathf.Max(
    1,
    Mathf.FloorToInt(
        totalAngleRadians / angleStepRadians
    )
);

            dominoCount = intervals + 1;

            // Reject curves that cannot fit the minimum
            // number of dominoes at the intended spacing.
            // Do not squeeze extra dominoes into the curve.
            if (dominoCount < minDominoesPerLine)
                return null;
        }

        if (dominoCount < 2)
            return null;

        // ---------------------------------------------
        // CHOOSE CENTER
        // ---------------------------------------------

        // We deliberately choose a grid cell as center,
        // but domino positions themselves are NOT
        // restricted to the grid.
        Vector2Int centerCell =
            new Vector2Int(
                Random.Range(0, board.Width),
                Random.Range(0, board.Height));

        Vector3 center =
            board.CellToWorld(centerCell);

        CurvedPath result =
            new CurvedPath();

        HashSet<Vector2Int> checkedCells =
            new HashSet<Vector2Int>();

        // ---------------------------------------------
        // GENERATE SMOOTH CURVE
        // ---------------------------------------------

        for (int i = 0; i < dominoCount; i++)
        {
            float t;

            if (shape == PathShape.Circle)
            {
                // Do NOT duplicate 0 and 360 degrees.
                t = i / (float)dominoCount;
            }
            else
            {
                // Arc / half-circle should include
                // both ends.
                t =
                    dominoCount <= 1
                        ? 0f
                        : i / (float)(dominoCount - 1);
            }

            float angleDegrees =
                startAngle +
                sweepDegrees * t;

            float angle =
                angleDegrees *
                Mathf.Deg2Rad;

            // -----------------------------------------
            // EXACT WORLD POSITION
            // -----------------------------------------

            Vector3 position =
                center +
                new Vector3(
                    Mathf.Cos(angle) * radius,
                    0f,
                    Mathf.Sin(angle) * radius);

            // -----------------------------------------
            // EXACT CURVE TANGENT
            // -----------------------------------------

            Vector3 tangent =
                new Vector3(
                    -Mathf.Sin(angle),
                    0f,
                    Mathf.Cos(angle));

            tangent *= directionSign;

            tangent.Normalize();

            // -----------------------------------------
            // MAP TO GRID ONLY FOR VALIDATION
            // -----------------------------------------

            Vector2Int cell =
                board.WorldToCell(position);

            if (!board.IsInside(cell))
                return null;

            // Only check each mapped cell once.
            if (checkedCells.Add(cell))
            {
                if (!IsCellClearFromOtherLines(
                        cell,
                        segmentGapCells))
                {
                    return null;
                }

                result.occupiedCells.Add(cell);
            }

            result.positions.Add(position);
            result.directions.Add(tangent);
        }

        if (result.positions.Count <
            minDominoesPerLine)
        {
            return null;
        }
        const float tolerance = 0.0001f;

        for (int i = 1; i < result.positions.Count; i++)
        {
            float distance = Vector3.Distance(
                result.positions[i - 1],
                result.positions[i]
            );

            if (distance < dominoSpacing - tolerance)
            {
                Debug.LogWarning(
                    $"Curved path rejected: spacing {distance:F3}, " +
                    $"minimum {dominoSpacing:F3}"
                );

                return null;
            }
        }

        // Full circles must also check the gap
        // between the last and first domino.
        if (shape == PathShape.Circle)
        {
            float closingDistance = Vector3.Distance(
                result.positions[result.positions.Count - 1],
                result.positions[0]
            );

            if (closingDistance < dominoSpacing - tolerance)
                return null;
        }

        return result;
    }

    private Vector2Int GetDirectionStep(
    LineDirection direction)
    {
        switch (direction)
        {
            case LineDirection.LeftToRight:
                return new Vector2Int(1, 0);

            case LineDirection.RightToLeft:
                return new Vector2Int(-1, 0);

            case LineDirection.BottomToTop:
                return new Vector2Int(0, 1);

            case LineDirection.TopToBottom:
                return new Vector2Int(0, -1);

            case LineDirection.BottomLeftToTopRight:
                return new Vector2Int(1, 1);

            case LineDirection.TopRightToBottomLeft:
                return new Vector2Int(-1, -1);

            case LineDirection.TopLeftToBottomRight:
                return new Vector2Int(1, -1);

            case LineDirection.BottomRightToTopLeft:
                return new Vector2Int(-1, 1);
        }

        return Vector2Int.right;
    }

    private bool TryGetRandomStartCell(
    out Vector2Int result)
    {
        const int attempts = 30;

        for (int i = 0; i < attempts; i++)
        {
            Vector2Int cell =
                new Vector2Int(
                    Random.Range(0, board.Width),
                    Random.Range(0, board.Height));

            if (IsCellClearFromOtherLines(
                    cell,
                    segmentGapCells))
            {
                result = cell;
                return true;
            }
        }

        result = default;
        return false;
    }

    private List<Vector2Int> TryCreateStraightPath(
    Vector2Int start,
    Vector2Int step,
    int desiredLength)
    {
        List<Vector2Int> path =
            new List<Vector2Int>();

        Vector2Int current =
            start;

        for (int i = 0; i < desiredLength; i++)
        {
            // Outside board.
            if (!board.IsInside(current))
                break;

            // IMPORTANT:
            // Keep distance from every PREVIOUS line.
            if (!IsCellClearFromOtherLines(
                    current,
                    segmentGapCells))
            {
                break;
            }

            path.Add(current);

            current += step;
        }

        // Don't create tiny useless lines.
        if (path.Count < minDominoesPerLine)
            return null;

        return path;
    }


    private bool IsCellClearFromOtherLines(Vector2Int cell, int gap)
    {
        if (!board.IsInside(cell))
            return false;

        var key = (cell, gap);
        if (!clearanceByCell.TryGetValue(key, out bool clear))
        {
            clear = CheckCellClearance(cell, gap);
            clearanceByCell.Add(key, clear);
        }

        return clear;
    }

    private bool CheckCellClearance(Vector2Int cell, int gap)
    {
        // Never allow the exact occupied cell.
        if (board.IsOccupied(cell))
            return false;

        // Check surrounding cells.
        for (int x = -gap; x <= gap; x++)
        {
            for (int y = -gap; y <= gap; y++)
            {
                Vector2Int nearby =
                    new Vector2Int(
                        cell.x + x,
                        cell.y + y
                    );

                // Outside board does not matter here.
                if (!board.IsInside(nearby))
                    continue;

                if (board.IsOccupied(nearby))
                    return false;
            }
        }

        return true;
    }




    // =========================================================
    // CREATE PROCEDURAL LINE
    // =========================================================


    private DominoLine CreateProceduralLine(
        List<Vector2Int> path,
        int lineIndex)
    {
        if (path == null || path.Count < 2)
            return null;

        // Keep original grid reservation unchanged.
        foreach (Vector2Int cell in path)
        {
            if (board.IsOccupied(cell))
                return null;
        }

        DominoLine line = Instantiate(
            linePrefab,
            generatedRoot);

        line.name = $"Generated_Line_{lineIndex:000}";
        line.useGeneratedBlocking = true;
        line.blockedByLines.Clear();

        freeSpaceScores.Clear();
        clearanceByCell.Clear();
        foreach (Vector2Int cell in path)
            board.Occupy(cell);

        Vector3 start = board.CellToWorld(path[0]);
        Vector3 end = board.CellToWorld(path[path.Count - 1]);

        Vector3 direction = end - start;
        direction.y = 0f;

        float length = direction.magnitude;

        if (length < 0.001f)
        {
            Destroy(line.gameObject);
            return null;
        }

        direction.Normalize();

        // Use the same endpoints, but control the
        // number of dominoes independently.
        int intervals = Mathf.Max(
            1,
            Mathf.RoundToInt(length / dominoSpacing));

        int dominoCount = intervals + 1;

        Quaternion rotation =
            Quaternion.LookRotation(direction, Vector3.up) *
            Quaternion.Euler(rotationOffset);

        for (int i = 0; i < dominoCount; i++)
        {
            float t = i / (float)intervals;

            Vector3 position = Vector3.Lerp(
                start, end, t);

            position.y += groundOffset;

            Domino domino = Instantiate(
                dominoPrefab,
                line.transform);

            domino.name = $"Domino_{i:000}";
            domino.transform.position = position;
            domino.transform.rotation = rotation;

            domino.SetRevealSize(
                cellSize + revealOverlap);

            generatedDominoCount++;
        }

        line.AutoConnect();
        generatedLineCount++;

        return line;
    }


    readonly Dictionary<DominoLine,PathShape> legacyCurves = new();

    private DominoLine CreateCurvedProceduralLine(
    CurvedPath path,
    int lineIndex, PathShape shape)
    {
        if (path == null ||
            path.positions == null ||
            path.positions.Count < 2)
        {
            return null;
        }

        DominoLine line =
            Instantiate(
                linePrefab,
                generatedRoot);

        legacyCurves[line]=shape;
        line.name =
            $"Generated_Curve_{lineIndex:000}";

        line.useGeneratedBlocking = true;
        line.blockedByLines.Clear();

        // ---------------------------------------------
        // RESERVE GRID SPACE
        // ---------------------------------------------

        freeSpaceScores.Clear();
        clearanceByCell.Clear();
        foreach (Vector2Int cell
                 in path.occupiedCells)
        {
            if (board.IsInside(cell))
                board.Occupy(cell);
        }

        // Reserve the physical area that these curved
        // dominoes will sweep through when they fall.
        // This prevents FUTURE generated lines from
        // entering the curve's fall corridor.
        ReserveCurvedFallSpace(path);

        // ---------------------------------------------
        // CREATE DOMINOES
        // ---------------------------------------------

        for (int i = 0;
             i < path.positions.Count;
             i++)
        {
            Vector3 worldPosition =
                path.positions[i];

            worldPosition.y +=
                groundOffset;

            Domino domino =
                Instantiate(
                    dominoPrefab,
                    line.transform);

            domino.SetRevealSize(
                cellSize + revealOverlap);

            domino.name =
                $"Domino_{i:000}";

            domino.transform.position =
                worldPosition;

            // Exact tangent calculated from the circle.
            Vector3 direction =
                path.directions[i];

            if (direction.sqrMagnitude >
                0.001f)
            {
                Quaternion rotation =
                    Quaternion.LookRotation(
                        direction,
                        Vector3.up);

                rotation *=
                    Quaternion.Euler(
                        rotationOffset);

                domino.transform.rotation =
                    rotation;
            }

            generatedDominoCount++;
        }

        line.AutoConnect();

        generatedLineCount++;

        return line;
    }

    private bool IsCurvedCandidateEndSafe(
    CurvedPath path)
    {
        if (path == null ||
            path.positions.Count < 2)
        {
            return false;
        }

        Vector3 previous =
            path.positions[
                path.positions.Count - 2];

        Vector3 last =
            path.positions[
                path.positions.Count - 1];

        previous.y += groundOffset;
        last.y += groundOffset;

        Vector3 direction =
            last - previous;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return false;

        direction.Normalize();

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return false;

        Bounds bounds =
            prefabCollider.bounds;

        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        DominoFallArea candidateArea =
            new DominoFallArea
            {
                start =
                    last +
                    direction * 0.05f,

                end =
                    last +
                    direction * fallReach,

                radius =
                    Mathf.Max(
                        bounds.extents.x,
                        bounds.extents.z)
                    + endFallPadding,

                direction = direction
            };

        foreach (DominoLine existingLine
                 in generatedLines)
        {
            if (existingLine == null)
                continue;

            if (!TryGetExistingLineFallArea(
                    existingLine,
                    out DominoFallArea existingArea))
            {
                continue;
            }

            if (!AreEndsFacingEachOther(
                    candidateArea,
                    existingArea))
            {
                continue;
            }

            Vector3 a =
                candidateArea.start;

            Vector3 b =
                existingArea.start;

            a.y = 0f;
            b.y = 0f;

            float distance =
                Vector3.Distance(a, b);

            float candidateReach =
                Vector3.Distance(
                    candidateArea.start,
                    candidateArea.end);

            float existingReach =
                Vector3.Distance(
                    existingArea.start,
                    existingArea.end);

            float requiredDistance =
                candidateReach +
                existingReach +
                0.03f;

            if (distance < requiredDistance)
                return false;
        }

        return true;
    }


    // =========================================================
    // PATH DIRECTION
    // =========================================================

    private Vector3 GetPathDirection(
        List<Vector2Int> path,
        int index)
    {
        if (path == null ||
            path.Count < 2)
        {
            return Vector3.forward;
        }


        Vector2Int from;
        Vector2Int to;


        if (index <
            path.Count - 1)
        {
            from =
                path[index];

            to =
                path[index + 1];
        }
        else
        {
            from =
                path[index - 1];

            to =
                path[index];
        }


        Vector3 fromWorld =
            board.CellToWorld(
                from
            );


        Vector3 toWorld =
            board.CellToWorld(
                to
            );


        Vector3 direction =
            toWorld -
            fromWorld;


        direction.y = 0f;


        if (direction.sqrMagnitude <
            0.001f)
        {
            return Vector3.forward;
        }


        return direction.normalized;
    }



    private bool TryGetExistingLineFallArea(
    DominoLine line,
    out DominoFallArea area)
    {
        area = default;

        if (line == null ||
            line.dominoes == null ||
            line.dominoes.Count < 2)
        {
            return false;
        }

        Domino last =
            line.dominoes[
                line.dominoes.Count - 1];

        Domino previous =
            line.dominoes[
                line.dominoes.Count - 2];

        if (last == null ||
            previous == null)
        {
            return false;
        }

        Vector3 direction =
            last.transform.position -
            previous.transform.position;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return false;

        direction.Normalize();

        Collider collider =
            last.GetComponentInChildren<Collider>();

        if (collider == null)
            return false;

        Bounds bounds =
            collider.bounds;

        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        float radius =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z)
            + endFallPadding;

        Vector3 start =
            last.transform.position +
            direction * 0.05f;

        Vector3 end =
            last.transform.position +
            direction * fallReach;

        start.y = last.transform.position.y;
        end.y = last.transform.position.y;

        area = new DominoFallArea
        {
            start = start,
            end = end,
            radius = radius,
            direction = direction
        };

        return true;
    }


    private bool TryGetCandidateFallArea(
    List<Vector2Int> path,
    out DominoFallArea area)
    {
        area = default;

        if (path == null ||
            path.Count < 2)
        {
            return false;
        }

        Vector2Int previousCell =
            path[path.Count - 2];

        Vector2Int lastCell =
            path[path.Count - 1];

        Vector3 previousPosition =
            board.CellToWorld(previousCell);

        Vector3 lastPosition =
            board.CellToWorld(lastCell);

        previousPosition.y += groundOffset;
        lastPosition.y += groundOffset;

        Vector3 direction =
            lastPosition -
            previousPosition;

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return false;

        direction.Normalize();

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
        {
            Debug.LogError(
                "Domino prefab needs a Collider.");

            return false;
        }

        Bounds bounds =
            prefabCollider.bounds;

        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        float radius =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z)
            + endFallPadding;

        Vector3 start =
            lastPosition +
            direction * 0.05f;

        Vector3 end =
            lastPosition +
            direction * fallReach;

        start.y = lastPosition.y;
        end.y = lastPosition.y;

        area = new DominoFallArea
        {
            start = start,
            end = end,
            radius = radius,
            direction = direction
        };

        return true;
    }


    private bool AreEndsFacingEachOther(
    DominoFallArea a,
    DominoFallArea b)
    {
        Vector3 fromAToB =
            b.start - a.start;

        fromAToB.y = 0f;

        if (fromAToB.sqrMagnitude < 0.001f)
            return true;

        fromAToB.Normalize();

        Vector3 fromBToA =
            -fromAToB;

        float aFacesB =
            Vector3.Dot(
                a.direction,
                fromAToB);

        float bFacesA =
            Vector3.Dot(
                b.direction,
                fromBToA);

        // > 0 means each line is generally pointing
        // toward the other.
        return
            aFacesB > 0.25f &&
            bFacesA > 0.25f;
    }

    // =========================================================
    // DEPENDENCY DEBUGGING
    // =========================================================

    private void DebugGeneratedDependencies()
    {
        foreach (
            DominoLine line
            in generatedLines)
        {
            if (line == null)
                continue;


            if (line.blockedByLines.Count == 0)
            {
                //Debug.Log(
                //    $"{line.name} = FREE"
                //);

                continue;
            }


            string blockerNames = "";


            for (
                int i = 0;
                i < line.blockedByLines.Count;
                i++)
            {
                DominoLine blocker =
                    line.blockedByLines[i];


                if (blocker == null)
                    continue;


                if (blockerNames.Length > 0)
                {
                    blockerNames += ", ";
                }


                blockerNames +=
                    blocker.name;
            }


            //Debug.Log(
            //    $"{line.name} BLOCKED BY: " +
            //    blockerNames
            //);
        }
    }


    // =========================================================
    // ROOT
    // =========================================================

    private void CreateGeneratedRoot()
    {
        GameObject root =
            new GameObject(
                "_GeneratedLevel"
            );


        root.transform.SetParent(
            transform
        );


        root.transform.localPosition =
            Vector3.zero;


        root.transform.localRotation =
            Quaternion.identity;


        root.transform.localScale =
            Vector3.one;


        generatedRoot =
            root.transform;
    }


    // =========================================================
    // CLEAR
    // =========================================================

    public void ClearLevel()
    {
        CampaignSummary = null;
        Transform existing =
            transform.Find(
                "_GeneratedLevel"
            );


        if (existing != null)
        {
#if UNITY_EDITOR

            if (!Application.isPlaying)
            {
                DestroyImmediate(
                    existing.gameObject
                );
            }
            else
            {
                Destroy(
                    existing.gameObject
                );
            }

#else

            Destroy(
                existing.gameObject
            );

#endif
        }


        generatedRoot = null;

        board = null;

        blockerPairs.Clear();
        freeSpaceScores.Clear();
        clearanceByCell.Clear();
        spiralPaths.Clear();
        guidedStraightScores.Clear();
        generatedLines.Clear();

        generatedDominoCount = 0;
        generatedLineCount = 0;
    }


    // =========================================================
    // VALIDATION
    // =========================================================

    private bool ValidateSettings()
    {
        if (dominoPrefab == null)
        {
            Debug.LogError(
                "ProceduralLevelGenerator: Domino Prefab is missing."
            );

            return false;
        }


        if (linePrefab == null)
        {
            Debug.LogError(
                "ProceduralLevelGenerator: Line Prefab is missing."
            );

            return false;
        }


        if (groundTransform == null)
        {
            Debug.LogError(
                "ProceduralLevelGenerator: Ground Transform is missing."
            );

            return false;
        }


        if (groundRenderer == null)
        {
            Debug.LogError(
                "ProceduralLevelGenerator: Ground Renderer is missing."
            );

            return false;
        }


        if (cellSize <= 0f)
        {
            Debug.LogError(
                "Cell Size must be greater than zero."
            );

            return false;
        }


        if (minDominoesPerLine < 2)
        {
            Debug.LogError(
                "Min Dominoes Per Line must be at least 2."
            );

            return false;
        }


        if (maxDominoesPerLine <
            minDominoesPerLine)
        {
            Debug.LogError(
                "Max Dominoes Per Line must be >= Min Dominoes Per Line."
            );

            return false;
        }


        if (rowSpacing < 1)
        {
            Debug.LogError(
                "Row Spacing must be at least 1."
            );

            return false;
        }


        if (maxBlockersPerLine < 1)
        {
            Debug.LogError(
                "Max Blockers Per Line must be at least 1."
            );

            return false;
        }


        return true;
    }

    private bool HasEnoughCurvedPhysicalClearance(
    CurvedPath candidatePath)
    {
        if (candidatePath == null ||
            candidatePath.positions == null)
        {
            return false;
        }

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return false;

        // Horizontal footprint of one standing domino.
        float dominoRadius =
            Mathf.Max(
                prefabCollider.bounds.extents.x,
                prefabCollider.bounds.extents.z
            );

        float requiredDistance =
            dominoRadius * 2f +
            minimumDominoClearance;

        float requiredDistanceSqr =
            requiredDistance * requiredDistance;

        foreach (Vector3 candidatePosition
                 in candidatePath.positions)
        {
            Vector3 candidate = candidatePosition;
            candidate.y = 0f;

            foreach (DominoLine existingLine
                     in generatedLines)
            {
                if (existingLine == null ||
                    existingLine.dominoes == null)
                {
                    continue;
                }

                foreach (Domino existingDomino
                         in existingLine.dominoes)
                {
                    if (existingDomino == null)
                        continue;

                    Vector3 existing =
                        existingDomino.transform.position;

                    existing.y = 0f;

                    if ((candidate - existing).sqrMagnitude <
                        requiredDistanceSqr)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private bool HasSafeCurvedFallCorridors(CurvedPath candidatePath)
    {
        if (candidatePath == null ||
            candidatePath.positions == null ||
            candidatePath.directions == null)
        {
            return false;
        }

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return false;

        Bounds bounds =
            prefabCollider.bounds;

        // Maximum horizontal reach of a falling domino.
        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        float dominoRadius =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z
            );

        float fallRadius =
            dominoRadius +
            endFallPadding;

        // =====================================================
        // CHECK EVERY DOMINO OF THIS CURVE
        // AGAINST EVERY DOMINO OF EXISTING LINES
        // =====================================================

        for (int i = 0;
             i < candidatePath.positions.Count;
             i++)
        {
            Vector3 start =
                candidatePath.positions[i];

            Vector3 direction =
    GetRuntimeCurvedFallDirection(
        candidatePath,
        i
    );

            start.y = 0f;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                continue;

            direction.Normalize();

            Vector3 end =
                start +
                direction * fallReach;

            foreach (DominoLine existingLine
                     in generatedLines)
            {
                if (existingLine == null ||
                    existingLine.dominoes == null)
                {
                    continue;
                }

                foreach (Domino existingDomino
                         in existingLine.dominoes)
                {
                    if (existingDomino == null)
                        continue;

                    Vector3 existingPosition =
                        existingDomino.transform.position;

                    existingPosition.y = 0f;

                    float distance =
                        DistancePointToSegmentXZ(
                            existingPosition,
                            start,
                            end
                        );

                    float requiredClearance =
                        fallRadius +
                        dominoRadius +
                        minimumDominoClearance;

                    if (distance <
                        requiredClearance)
                    {
                        // This curved domino could physically
                        // fall into another generated line.
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private bool HasSafeCurvedSweepAgainstOtherLines(
    CurvedPath candidatePath)
    {
        if (candidatePath == null ||
            candidatePath.positions == null ||
            candidatePath.positions.Count == 0)
        {
            return false;
        }

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return false;

        Bounds bounds =
            prefabCollider.bounds;

        // Height of the domino represents approximately how far
        // its upper end can sweep away from its standing position.
        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        float dominoHalfWidth =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z
            );

        // Do NOT use the complete fall height as a circle around
        // the domino. That would reject almost every useful curve.
        //
        // We use a fraction representing the sideways swept region.
        float sweepRadius =
            fallReach * 0.55f +
            dominoHalfWidth +
            endFallPadding;

        float otherRadius =
            dominoHalfWidth;

        float requiredDistance =
            sweepRadius +
            otherRadius +
            minimumDominoClearance;

        float requiredDistanceSqr =
            requiredDistance *
            requiredDistance;

        foreach (Vector3 candidatePosition
                 in candidatePath.positions)
        {
            Vector3 candidate =
                candidatePosition;

            candidate.y = 0f;

            foreach (DominoLine existingLine
                     in generatedLines)
            {
                if (existingLine == null ||
                    existingLine.dominoes == null)
                {
                    continue;
                }

                foreach (Domino existingDomino
                         in existingLine.dominoes)
                {
                    if (existingDomino == null)
                        continue;

                    Vector3 existing =
                        existingDomino.transform.position;

                    existing.y = 0f;

                    if ((candidate - existing).sqrMagnitude <
                        requiredDistanceSqr)
                    {
                        return false;
                    }
                }
            }
        }

        return true;
    }

    private void ReserveCurvedFallSpace(
    CurvedPath path)
    {
        if (path == null ||
            path.positions == null ||
            path.directions == null)
        {
            return;
        }

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return;

        Bounds bounds =
            prefabCollider.bounds;

        // How far the domino can physically reach while falling.
        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        // Small sideways safety around the falling domino.
        float halfWidth =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z
            );

        float safetyRadius =
            halfWidth +
            endFallPadding;

        // Sample much smaller than one grid cell so
        // we don't leave holes in the reserved corridor.
        float sampleStep =
            Mathf.Max(
                cellSize * 0.25f,
                0.02f
            );

        for (int i = 0;
             i < path.positions.Count;
             i++)
        {
            Vector3 start =
                path.positions[i];

            Vector3 direction =
    GetRuntimeCurvedFallDirection(
        path,
        i
    );

            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                continue;

            direction.Normalize();

            int samples =
                Mathf.CeilToInt(
                    fallReach / sampleStep
                );

            for (int s = 0;
                 s <= samples;
                 s++)
            {
                float distance =
                    Mathf.Min(
                        s * sampleStep,
                        fallReach
                    );

                Vector3 point =
                    start +
                    direction * distance;

                Vector2Int centerCell =
                    board.WorldToCell(point);

                // Reserve enough neighboring grid cells to
                // represent the physical width of the domino.
                int radiusCells =
                    Mathf.Max(
                        0,
                        Mathf.CeilToInt(
                            safetyRadius /
                            cellSize
                        )
                    );

                for (int x = -radiusCells;
                     x <= radiusCells;
                     x++)
                {
                    for (int y = -radiusCells;
                         y <= radiusCells;
                         y++)
                    {
                        Vector2Int cell =
                            new Vector2Int(
                                centerCell.x + x,
                                centerCell.y + y
                            );

                        if (!board.IsInside(cell))
                            continue;

                        // Check actual world-space distance so
                        // corners aren't reserved unnecessarily.
                        Vector3 cellWorld =
                            board.CellToWorld(cell);

                        Vector3 flatPoint = point;
                        flatPoint.y = 0f;

                        cellWorld.y = 0f;

                        float allowedRadius =
                            safetyRadius +
                            cellSize * 0.5f;

                        if (Vector3.Distance(
                                cellWorld,
                                flatPoint)
                            <= allowedRadius)
                        {
                            board.Occupy(cell);
                        }
                    }
                }
            }
        }
    }


    private bool HasSafeInternalCurvedFallCorridors(
    CurvedPath path)
    {
        if (path == null ||
            path.positions == null ||
            path.directions == null ||
            path.positions.Count < 3)
        {
            return false;
        }

        Collider prefabCollider =
            dominoPrefab.GetComponentInChildren<Collider>();

        if (prefabCollider == null)
            return false;

        Bounds bounds =
            prefabCollider.bounds;

        float fallReach =
            bounds.size.y *
            endFallReachMultiplier;

        float dominoRadius =
            Mathf.Max(
                bounds.extents.x,
                bounds.extents.z
            );

        float requiredClearance =
            dominoRadius * 2f +
            endFallPadding;

        int count =
            path.positions.Count;

        for (int i = 0; i < count; i++)
        {
            Vector3 start =
                path.positions[i];

            Vector3 direction =
    GetRuntimeCurvedFallDirection(
        path,
        i
    );

            start.y = 0f;
            direction.y = 0f;

            if (direction.sqrMagnitude < 0.001f)
                continue;

            direction.Normalize();

            Vector3 end =
                start +
                direction * fallReach;

            for (int j = 0; j < count; j++)
            {
                if (i == j)
                    continue;

                // Immediate neighbors are SUPPOSED
                // to interact with each other.
                // A falling domino is expected to interact with
                // several following dominoes in its own chain.
                int expectedChainNeighbors = Mathf.Max(
                    1,
                    Mathf.CeilToInt(fallReach / dominoSpacing) + 1
                );

                // Ignore the normal forward chain interaction.
                // Still check nonlocal collisions and backward overlaps.
                if (j > i && j - i <= expectedChainNeighbors)
                    continue;

                if (j == i - 1)
                    continue;

                // Full circle:
                // first and last are also neighbors.
                bool wrapNeighbor =
                    (i == 0 && j == count - 1) ||
                    (j == 0 && i == count - 1);

                if (wrapNeighbor)
                    continue;

                Vector3 other =
                    path.positions[j];

                other.y = 0f;

                float distance =
                    DistancePointToSegmentXZ(
                        other,
                        start,
                        end
                    );

                if (distance < requiredClearance)
                {
                    return false;
                }
            }
        }

        return true;
    }



    private bool ValidatePlayableFallOrder()
    {
        // CalculateBlocking has already synced the generated transforms.
        HashSet<DominoLine> allLines =
            new HashSet<DominoLine>();

        foreach (DominoLine line in generatedLines)
        {
            if (line != null)
                allLines.Add(line);
        }

        int checkedLines = 0;

        foreach (DominoLine playableLine in generatedLines)
        {
            if (playableLine == null)
                continue;

            // Find every line that must fall before
            // this line becomes playable.
            HashSet<DominoLine> prerequisites =
                new HashSet<DominoLine>();

            if (!CollectAllPrerequisites(
                    playableLine,
                    prerequisites,
                    new HashSet<DominoLine>()))
            {
                Debug.LogWarning(
                    $"CYCLIC BLOCKERS | {playableLine.name}");

                return false;
            }

            // Worst-case configuration:
            // All prerequisites have fallen,
            // but every other line is still standing.
            HashSet<DominoLine> standingLines =
                new HashSet<DominoLine>(allLines);

            foreach (DominoLine prerequisite in prerequisites)
            {
                standingLines.Remove(prerequisite);
            }

            // Check ALL dominoes in this line.
            // This works for straight and curved lines.
            if (!CanPlayableLineFallSafely(
                    playableLine,
                    standingLines))
            {
                Debug.LogWarning(
                    $"UNSAFE PLAYABLE LINE | " +
                    $"{playableLine.name} | " +
                    $"Prerequisites={prerequisites.Count} | " +
                    $"Standing={standingLines.Count - 1}");

                return false;
            }

            checkedLines++;
        }

        Debug.Log(
            $"ALL PLAYABLE CHOICES VALID | " +
            $"Lines={checkedLines}");

        return true;
    }



    private bool CollectAllPrerequisites(
        DominoLine line,
        HashSet<DominoLine> result,
        HashSet<DominoLine> visiting)
    {
        if (line == null)
            return true;

        // Detect dependency cycles.
        if (!visiting.Add(line))
            return false;

        if (line.blockedByLines != null)
        {
            foreach (DominoLine blocker in line.blockedByLines)
            {
                if (blocker == null)
                    continue;

                if (visiting.Contains(blocker))
                    return false;

                if (result.Add(blocker))
                {
                    if (!CollectAllPrerequisites(
                            blocker,
                            result,
                            visiting))
                    {
                        return false;
                    }
                }
            }
        }

        visiting.Remove(line);
        return true;
    }


    private bool TryGenerateGuidedCurvedBlockedLine(int lineIndex)
    {
        if (generatedLines.Count == 0 ||
            dominoPrefab == null ||
            blockingCalculator == null ||
            board == null)
        {
            return false;
        }

        BoxCollider prefabBox =
            dominoPrefab.GetComponentInChildren<BoxCollider>();

        if (prefabBox == null)
            return false;

        Vector3 scale = prefabBox.transform.lossyScale;

        Vector3 size = Vector3.Scale(
            prefabBox.size,
            new Vector3(
                Mathf.Abs(scale.x),
                Mathf.Abs(scale.y),
                Mathf.Abs(scale.z)));

        float reach =
            size.y * blockingCalculator.fallReachMultiplier;

        if (reach <= 0.001f)
            return false;

        int requestedBlockers =
            ChooseTargetBlockerCount();

        // Snapshot of occupancy before searching.
        HashSet<Vector2Int> occupiedBeforeSearch =
            CaptureOccupiedCells();

        // Retain only the best curved candidates.
        List<(CurvedPath path, PathShape shape, float score)>
            curvedCandidates =
                new List<(CurvedPath, PathShape, float)>();

        int candidateLimit =
            Mathf.Max(1, maxRankedCurvedCandidates);

        // =============================================
        // PHASE 1: GENERATE AND SCORE CURVED PATHS
        // =============================================

        for (int attempt = 0;
             attempt < guidedBlockerAttempts &&
             !GenerationTimeExpired();
             attempt++)
        {
            if (!TrySelectFreeSpaceBlocker(
                    out DominoLine blocker,
                    out Domino target))
            {
                continue;
            }

            if (target == null)
                continue;

            PathShape shape =
                GetRandomPathShape();

            if (shape == PathShape.Straight)
                continue;

            CurvedPath source =
                TryCreateCurvedPath(shape);

            if (source == null ||
                source.positions == null ||
                source.directions == null ||
                source.positions.Count < 2 ||
                source.directions.Count != source.positions.Count)
            {
                continue;
            }

            int lastIndex =
                source.positions.Count - 1;

            Vector3 originalDirection =
                source.positions[lastIndex] -
                source.positions[lastIndex - 1];

            originalDirection.y = 0f;

            if (originalDirection.sqrMagnitude < 0.0001f)
                continue;

            originalDirection.Normalize();

            LineDirection selectedDirection =
                GetRandomLineDirection();

            Vector2Int step =
                GetDirectionStep(selectedDirection);

            Vector3 forward =
                new Vector3(step.x, 0f, step.y);

            if (forward.sqrMagnitude < 0.0001f)
                continue;

            forward.Normalize();

            Quaternion rotation =
                Quaternion.FromToRotation(
                    originalDirection,
                    forward);

            // Preserve the original end-domino
            // blocker targeting behavior.
            Vector3 desiredEnd =
                target.transform.position -
                forward * reach;

            Vector3 sourceEnd =
                source.positions[lastIndex];

            desiredEnd.y = sourceEnd.y;

            CurvedPath candidatePath =
                new CurvedPath();

            HashSet<Vector2Int> usedCells =
                new HashSet<Vector2Int>();

            bool valid = true;

            // =========================================
            // TRANSFORM THE COMPLETE CURVE
            // =========================================

            for (int i = 0;
                 i < source.positions.Count;
                 i++)
            {
                Vector3 position =
                    desiredEnd +
                    rotation *
                    (source.positions[i] - sourceEnd);

                Vector2Int cell =
                    board.WorldToCell(position);

                if (!board.IsInside(cell))
                {
                    valid = false;
                    break;
                }

                if (usedCells.Add(cell))
                {
                    if (!IsCellClearFromOtherLines(
                            cell,
                            segmentGapCells))
                    {
                        valid = false;
                        break;
                    }

                    candidatePath.occupiedCells.Add(cell);
                }

                candidatePath.positions.Add(position);

                Vector3 direction =
                    rotation * source.directions[i];

                direction.y = 0f;

                if (direction.sqrMagnitude < 0.0001f)
                {
                    valid = false;
                    break;
                }

                candidatePath.directions.Add(
                    direction.normalized);
            }

            if (!valid)
                continue;

            // =========================================
            // PRESERVE CURVED PHYSICAL SAFETY CHECKS
            // =========================================

            if (!HasEnoughCurvedPhysicalClearance(
                    candidatePath))
            {
                continue;
            }

            if (!HasSafeInternalCurvedFallCorridors(
                    candidatePath))
            {
                continue;
            }

            // Do not reject intentional cross-line
            // blocking contacts here.
            //
            // TryAcceptGeneratedLine will validate
            // the actual dependencies and fall order.

            // =========================================
            // SCORE ACTUAL PATH COVERAGE
            // =========================================

            float score =
                ScoreCandidatePathCoverage(
                    candidatePath.occupiedCells,
                    occupiedBeforeSearch);

            if (score == float.MinValue)
                continue;

            // Keep only the highest-scoring paths.
            if (curvedCandidates.Count < candidateLimit)
            {
                curvedCandidates.Add(
                    (candidatePath, shape, score));
            }
            else
            {
                int worstIndex = 0;

                for (int j = 1;
                     j < curvedCandidates.Count;
                     j++)
                {
                    if (curvedCandidates[j].score <
                        curvedCandidates[worstIndex].score)
                    {
                        worstIndex = j;
                    }
                }

                if (score >
                    curvedCandidates[worstIndex].score)
                {
                    curvedCandidates[worstIndex] =
                        (candidatePath, shape, score);
                }
            }
        }

        if (curvedCandidates.Count == 0)
            return false;

        // =============================================
        // PHASE 2: TRY BEST CANDIDATES FIRST
        // =============================================

        curvedCandidates.Sort(
            (a, b) => b.score.CompareTo(a.score));

        for (int i = 0;
             i < curvedCandidates.Count &&
             !GenerationTimeExpired();
             i++)
        {
            HashSet<Vector2Int> occupiedBefore =
                CaptureOccupiedCells();

            DominoLine candidate =
                CreateCurvedProceduralLine(
                    curvedCandidates[i].path,
                    lineIndex, curvedCandidates[i].shape);

            if (candidate == null)
                continue;

            int desiredBlockers =
    GetRequiredBlockersForAttempt(
        requestedBlockers,
        i,
        curvedCandidates.Count);

            bool accepted =
                TryAcceptGeneratedLine(
                    candidate,
                    occupiedBefore,
                    true,
                    desiredBlockers);

            if (!accepted)
                continue;

            if (logGuidedPlacement)
            {
                int blockerCount =
                    candidate.blockedByLines != null
                        ? candidate.blockedByLines.Count
                        : 0;

                Debug.Log(
                    $"GUIDED CURVED COVERAGE ACCEPTED | " +
                    $"Shape={curvedCandidates[i].shape} | " +
                    $"Line={candidate.name} | " +
                    $"Score={curvedCandidates[i].score:F1} | " +
                    $"Blockers={blockerCount} | " +
                    $"Candidates={curvedCandidates.Count}");
            }

            return true;
        }

        return false;
    }


    private bool CanPlayableLineFallSafely(
    DominoLine playableLine,
    HashSet<DominoLine> standingLines)
    {
        if (playableLine == null ||
            playableLine.dominoes == null ||
            playableLine.dominoes.Count < 2)
        {
            return false;
        }

        for (int i = 0;
             i < playableLine.dominoes.Count;
             i++)
        {
            Domino domino =
                playableLine.dominoes[i];

            if (domino == null)
                continue;

            Vector3 fallDirection =
                GetActualDominoFallDirection(
                    playableLine,
                    i);

            if (fallDirection.sqrMagnitude <
                0.001f)
            {
                return false;
            }

            if (standingLines.Count > 1 && DoesPlayableDominoHitStandingLine(
                    domino,
                    playableLine,
                    fallDirection,
                    standingLines))
            {
                Debug.LogWarning(
                    $"PLAYABLE LINE UNSAFE | " +
                    $"{playableLine.name} | " +
                    $"Domino={domino.name}");

                return false;
            }
        }

        return true;
    }


    private bool CanLineFallIntoOtherLine(
     DominoLine fallingLine,
     DominoLine otherLine,
     float fallReach
     )
    {
        if (fallingLine == null ||
            otherLine == null ||
            fallingLine.dominoes == null ||
            otherLine.dominoes == null ||
            fallingLine.dominoes.Count < 2)
        {
            return false;
        }

        for (int i = 0;
             i < fallingLine.dominoes.Count;
             i++)
        {
            Domino fallingDomino =
                fallingLine.dominoes[i];

            if (fallingDomino == null)
                continue;

            // ---------------------------------------------
            // ACTUAL RUNTIME FALL DIRECTION
            // ---------------------------------------------

            Vector3 fallDirection;

            if (i == 0)
            {
                Domino next =
                    fallingLine.dominoes[1];

                if (next == null)
                    continue;

                fallDirection =
                    next.transform.position -
                    fallingDomino.transform.position;
            }
            else
            {
                Domino previous =
                    fallingLine.dominoes[i - 1];

                if (previous == null)
                    continue;

                fallDirection =
                    fallingDomino.transform.position -
                    previous.transform.position;
            }

            fallDirection.y = 0f;

            if (fallDirection.sqrMagnitude < 0.001f)
                continue;

            fallDirection.Normalize();

            Vector3 sideDirection =
                Vector3.Cross(
                    Vector3.up,
                    fallDirection
                ).normalized;

            // ---------------------------------------------
            // GET REAL COLLIDER SIZE
            // ---------------------------------------------

            Collider fallingCollider =
                fallingDomino.GetComponentInChildren<Collider>();

            if (fallingCollider == null)
                continue;

            Bounds fallingBounds =
                fallingCollider.bounds;

            float fallingHalfWidth =
                Mathf.Min(
                    fallingBounds.extents.x,
                    fallingBounds.extents.z
                );

            // Small extra safety only.
            float sideSafety =
                fallingHalfWidth +
                endFallPadding;

            Vector3 start =
                fallingCollider.bounds.center;

            start.y = 0f;

            // ---------------------------------------------
            // CHECK OTHER LINE
            // ---------------------------------------------

            foreach (Domino otherDomino
                     in otherLine.dominoes)
            {
                if (otherDomino == null)
                    continue;

                Collider otherCollider =
                    otherDomino.GetComponentInChildren<Collider>();

                if (otherCollider == null)
                    continue;

                Vector3 otherPosition =
                    otherCollider.bounds.center;

                otherPosition.y = 0f;

                Vector3 relative =
                    otherPosition - start;

                float forward =
                    Vector3.Dot(
                        relative,
                        fallDirection
                    );

                float sideways =
                    Mathf.Abs(
                        Vector3.Dot(
                            relative,
                            sideDirection
                        )
                    );

                Bounds otherBounds =
                    otherCollider.bounds;

                float otherHalfWidth =
                    Mathf.Min(
                        otherBounds.extents.x,
                        otherBounds.extents.z
                    );

                // -----------------------------------------
                // FALL AREA
                // -----------------------------------------

                float allowedSideways =
                    sideSafety +
                    otherHalfWidth +
                    minimumDominoClearance;

                // IMPORTANT:
                // only check objects IN FRONT of the domino.
                //
                // This stops the validator from rejecting
                // nearby dominoes beside/behind the standing
                // domino at the beginning of the fall.
                float forwardStart =
                    fallingHalfWidth;

                float forwardEnd =
                    fallReach +
                    otherHalfWidth +
                    endFallPadding;

                bool insideForwardArea =
                    forward >= forwardStart &&
                    forward <= forwardEnd;

                bool insideSideArea =
                    sideways <= allowedSideways;

                if (insideForwardArea &&
                    insideSideArea)
                {
                    Debug.LogWarning(
                        $"REAL FALL COLLISION: " +
                        $"{fallingLine.name}/" +
                        $"{fallingDomino.name} -> " +
                        $"{otherLine.name}/" +
                        $"{otherDomino.name} | " +
                        $"Forward={forward:F3} " +
                        $"Side={sideways:F3} | " +
                        $"MaxForward={forwardEnd:F3} " +
                        $"MaxSide={allowedSideways:F3}"
                    );

                    return true;
                }
            }
        }

        return false;
    }

    private int EstimateNearbyBlockerLines(
    List<Vector2Int> candidatePath,
    int searchRadiusCells = 3)
    {
        if (candidatePath == null || candidatePath.Count == 0)
            return 0;

        HashSet<DominoLine> nearbyLines =
            new HashSet<DominoLine>();

        int radiusSquared = searchRadiusCells * searchRadiusCells;

        foreach (DominoLine existingLine in generatedLines)
        {
            if (existingLine == null ||
                existingLine.dominoes == null)
                continue;

            bool foundNearby = false;

            foreach (Domino domino in existingLine.dominoes)
            {
                if (domino == null)
                    continue;

                Vector2Int existingCell =
                    board.WorldToCell(domino.transform.position);

                foreach (Vector2Int candidateCell in candidatePath)
                {
                    int dx = candidateCell.x - existingCell.x;
                    int dy = candidateCell.y - existingCell.y;

                    if (dx * dx + dy * dy <= radiusSquared)
                    {
                        nearbyLines.Add(existingLine);
                        foundNearby = true;
                        break;
                    }
                }

                if (foundNearby)
                    break;
            }
        }

        return nearbyLines.Count;
    }

    private Vector3 GetRuntimeCurvedFallDirection(
    CurvedPath path,
    int index)
    {
        if (path == null ||
            path.positions == null ||
            path.positions.Count < 2 ||
            index < 0 ||
            index >= path.positions.Count)
        {
            return Vector3.zero;
        }

        Vector3 direction;

        // First domino is started manually.
        // Runtime StartChain() makes it fall toward domino 1.
        if (index == 0)
        {
            direction =
                path.positions[1] -
                path.positions[0];
        }
        else
        {
            // IMPORTANT:
            // Every later domino receives the direction from
            // the PREVIOUS domino when ActivateFromPrevious()
            // is called.
            direction =
                path.positions[index] -
                path.positions[index - 1];
        }

        direction.y = 0f;

        if (direction.sqrMagnitude < 0.001f)
            return Vector3.zero;

        return direction.normalized;
    }

    // =========================================================
    // GIZMOS
    // =========================================================

    private void OnDrawGizmosSelected()
    {
        if (cellSize <= 0f)
            return;


        int columns =
            board != null
                ? board.Width
                : CalculateColumns();


        int rows =
            board != null
                ? board.Height
                : CalculateRows();


        if (columns <= 0 ||
            rows <= 0)
        {
            return;
        }


        float width =
            (columns - 1) *
            cellSize;


        float depth =
            (rows - 1) *
            cellSize;


        Vector3 center =
            transform.position;


        if (groundRenderer != null)
        {
            center =
                groundRenderer.bounds.center;
        }


        Vector3 bottomLeft =
            center -
            new Vector3(
                width * 0.5f,
                0f,
                depth * 0.5f
            );


        bottomLeft.y +=
            0.02f;


        // Vertical grid lines.
        for (
            int x = 0;
            x < columns;
            x++)
        {
            Vector3 start =
                bottomLeft +
                Vector3.right *
                (x * cellSize);


            Vector3 end =
                start +
                Vector3.forward *
                depth;


            Gizmos.DrawLine(
                start,
                end
            );
        }


        // Horizontal grid lines.
        for (
            int y = 0;
            y < rows;
            y++)
        {
            Vector3 start =
                bottomLeft +
                Vector3.forward *
                (y * cellSize);


            Vector3 end =
                start +
                Vector3.right *
                width;


            Gizmos.DrawLine(
                start,
                end
            );
        }
    }

    private void OnDrawGizmos()
    {
        if (!drawRejectedCollision ||
            !hasRejectedCollision)
            return;

        if (rejectedFallingDomino == null ||
            rejectedStandingDomino == null)
            return;

        // Predicted falling collider at the rejection angle.
        Gizmos.color = Color.cyan;

        Matrix4x4 oldMatrix = Gizmos.matrix;

        Gizmos.matrix = Matrix4x4.TRS(
            rejectedSweepCenter,
            rejectedSweepRotation,
            Vector3.one);

        Gizmos.DrawWireCube(
            Vector3.zero,
            rejectedSweepHalfExtents * 2f);

        Gizmos.matrix = oldMatrix;

        // Falling domino: yellow.
        Gizmos.color = Color.yellow;
        Gizmos.DrawWireSphere(
            rejectedFallingDomino.transform.position,
            0.3f);

        // Standing domino that was hit: red.
        Gizmos.color = Color.red;
        Gizmos.DrawWireSphere(
            rejectedStandingDomino.transform.position,
            0.3f);

        // Connect the two original domino positions.
        Gizmos.color = Color.magenta;
        Gizmos.DrawLine(
            rejectedFallingDomino.transform.position,
            rejectedStandingDomino.transform.position);

#if UNITY_EDITOR
        UnityEditor.Handles.Label(
            rejectedFallingDomino.transform.position +
            Vector3.up * 1.2f,
            $"FALLING | {rejectedFallingDomino.name}\n" +
            $"Angle: {rejectedFallAngle:F1}");

        UnityEditor.Handles.Label(
            rejectedStandingDomino.transform.position +
            Vector3.up * 1.2f,
            $"COLLISION | {rejectedStandingDomino.name}");
#endif
    }
}