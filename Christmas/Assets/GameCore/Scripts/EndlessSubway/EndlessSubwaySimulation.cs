using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering;

namespace Christmas.GameCore.EndlessSubway
{
    /// <summary>
    /// A small Subway-Surfers-style loop.
    ///
    /// Logic stays on a straight +/-Z world: a fixed ring of chunks slides past a fixed camera and each
    /// wrapped chunk is moved forward by one ring length. The camera-space bend is a rendering-only
    /// operation inside EndlessSubwayCurvedUnlit.shader, so generation and movement never deal with arcs.
    /// </summary>
    [DisallowMultipleComponent]
    public sealed class EndlessSubwaySimulation : MonoBehaviour
    {
        private const int LaneCount = 3;
        private const float LaneSpacing = 2.5f;
        private const float LaneWidth = 2.15f;
        private const float RailOffset = 0.61f;
        private const float SidewalkInner = 4.15f;
        private const float SidewalkOuter = 28f;
        private const int SleepersPerChunk = 8;
        private const int DashCountPerDivider = 4;

        private const float BuildingProbability = 0.74f;
        private const float BillboardProbabilityAfterBuilding = 0.19f;
        private const float LampProbability = 0.88f;
        private const int GantryEvery = 4;

        private static readonly float[] SidewalkBreaks =
        {
            4.15f, 5.5f, 7.0f, 8.5f, 10.0f, 12.0f, 15.0f, 19.0f, 28f,
        };

        private static readonly int BaseColorId = Shader.PropertyToID("_BaseColor");
        private static readonly int ArcParamsId = Shader.PropertyToID("_SubwayArcParams");
        private static readonly int FogColorId = Shader.PropertyToID("_SubwayFogColor");
        private static readonly int FogRangeId = Shader.PropertyToID("_SubwayFogRange");

        [Header("Scene references")]
        [SerializeField] private Material curvedMaterial;
        [SerializeField] private Camera viewCamera;

        [Header("Endless ring")]
        [SerializeField, Range(8, 32)] private int chunkCount = 16;
        [SerializeField, Min(4f)] private float chunkLength = 12f;
        [SerializeField, Min(1f)] private float startSpeed = 14f;
        [SerializeField, Min(1f)] private float minSpeed = 6f;
        [SerializeField, Min(1f)] private float maxSpeed = 28f;
        [SerializeField, Min(0.5f)] private float speedChangeRate = 7f;
        [SerializeField] private int seed = 20261218;

        [Header("Convex arc view (rendering only)")]
        [Tooltip("How far the centre line is pushed down 100 m in front of the camera, in metres.")]
        [SerializeField, Range(0f, 20f)] private float aheadBendAt100m = 9.5f;
        [Tooltip("How far a point 10 m to the camera side is pushed down, in metres.")]
        [SerializeField, Range(0f, 4f)] private float sideBendAt10m = 1.2f;
        [SerializeField] private Color fogColor = SubwayDemoStyle.FogColor;
        [SerializeField, Min(0f)] private float fogStart = 18f;
        [SerializeField, Min(1f)] private float fogEnd = 132f;
        [SerializeField] private bool showHud = true;
        [SerializeField] private JellyWiperTransition wiperTransition;

        [Header("Jelly building loop (placeholder for music events)")]
        [Tooltip("Seconds between two automatically triggered jelly states.")]
        [SerializeField, Min(0.05f)] private float jellyStepInterval = 0.5f;

        private const int JellyCubeHeightSegments = 12;

        private readonly List<Chunk> _chunks = new List<Chunk>();
        private readonly List<JellyBuildingView> _jellyViews = new List<JellyBuildingView>();

        private Transform _runtimeRoot;
        private MaterialPropertyBlock _materialProperties;
        private Mesh _cubeMesh;
        private Mesh _cylinderMesh;
        private Mesh _sphereMesh;
        private Mesh _jellyCubeMesh;
        private Material _ownedFallbackMaterial;
        private bool _built;

        private double _totalDistance;
        private float _speed;
        private float _targetSpeed;
        private bool _paused;
        private long _recycledChunks;
        private int _activeDecorationCount;
        private int _activeGantryCount;
        private float _minChunkStartZ;
        private float _maxChunkStartZ;
        private float _jellyElapsed;
        private int _jellyStepIndex;

        private GUIStyle _titleStyle;
        private GUIStyle _statStyle;
        private GUIStyle _smallStyle;
        private GUIStyle _keyStyle;
        private GUIStyle _pausedStyle;

        public bool IsBuilt => _built;
        public int ChunkCount => chunkCount;
        public float ChunkLength => chunkLength;
        public double DistanceTravelled => _totalDistance;
        public float CurrentSpeed => _speed;
        public float TargetSpeed => _targetSpeed;
        public bool IsPaused => _paused;
        public long RecycledChunkCount => _recycledChunks;
        public int ActiveDecorationCount => _activeDecorationCount;
        public int ActiveGantryCount => _activeGantryCount;
        public float MinChunkStartZ => _minChunkStartZ;
        public float MaxChunkStartZ => _maxChunkStartZ;
        public float AheadBendAt100m => aheadBendAt100m;
        public float SideBendAt10m => sideBendAt10m;
        public float FogStart => fogStart;
        public float FogEnd => fogEnd;
        public float ViewDepthFor100mBend => aheadBendAt100m / 10000f;
        public float ViewDepthFor10mSideBend => sideBendAt10m / 100f;
        public JellyWiperTransition WiperTransition => wiperTransition;
        public bool IsHudSuppressedByTransition =>
            wiperTransition != null && wiperTransition.IsPlaying;
        public float JellyStepInterval => jellyStepInterval;
        public float JellyStepElapsed => _jellyElapsed;
        public int JellyStepIndex => _jellyStepIndex;

        private void Awake()
        {
            if (Application.isMobilePlatform)
            {
                Screen.orientation = ScreenOrientation.Portrait;
            }

            _speed = startSpeed;
            _targetSpeed = startSpeed;
            EnsureBuilt();
        }

        private void OnEnable()
        {
            if (_built)
            {
                ApplyArcParameters();
            }
        }

        private void OnDestroy()
        {
            if (_jellyCubeMesh != null)
            {
                Destroy(_jellyCubeMesh);
            }

            if (_ownedFallbackMaterial != null)
            {
                Destroy(_ownedFallbackMaterial);
            }
        }

        private void OnValidate()
        {
            chunkCount = Mathf.Clamp(chunkCount, 8, 32);
            chunkLength = Mathf.Max(4f, chunkLength);
            minSpeed = Mathf.Max(1f, minSpeed);
            maxSpeed = Mathf.Max(minSpeed, maxSpeed);
            startSpeed = Mathf.Clamp(startSpeed, minSpeed, maxSpeed);
            fogStart = Mathf.Max(0f, fogStart);
            fogEnd = Mathf.Max(fogStart + 1f, fogEnd);
            jellyStepInterval = Mathf.Max(0.05f, jellyStepInterval);

            if (Application.isPlaying && _built)
            {
                ApplyArcParameters();
            }
        }

        private void Update()
        {
            if (!_built)
            {
                return;
            }

            ReadInput();

            if (!_paused)
            {
                float dt = Mathf.Min(Time.deltaTime, 0.1f);
                _speed = Mathf.MoveTowards(_speed, _targetSpeed, speedChangeRate * dt);
                _totalDistance += (double)_speed * dt;
                UpdateChunks();
                AdvanceJelly(dt);
            }

            ApplyArcParameters();
        }

        /// <summary>
        /// Steps the endless loop explicitly. Useful for deterministic tests and tools; normal play calls
        /// this indirectly through Update. A paused runner is not consulted here, so a probe can step it.
        /// </summary>
        public void Advance(float deltaTime)
        {
            if (!_built)
            {
                EnsureBuilt();
            }

            if (deltaTime <= 0f || !_built)
            {
                return;
            }

            _totalDistance += (double)_speed * deltaTime;
            UpdateChunks();
            AdvanceJelly(deltaTime);
            ApplyArcParameters();
        }

        public void ResetRun()
        {
            if (!_built)
            {
                EnsureBuilt();
            }

            _totalDistance = 0d;
            _speed = startSpeed;
            _targetSpeed = startSpeed;
            _paused = false;
            _recycledChunks = 0;
            _activeDecorationCount = 0;
            _activeGantryCount = 0;

            for (int i = 0; i < _chunks.Count; i++)
            {
                _chunks[i].absoluteIndex = long.MinValue;
                _chunks[i].activeDecorations = 0;
                _chunks[i].hasGantry = false;
            }

            UpdateChunks();
            StartJellyLoop();
        }

        private void ReadInput()
        {
            Keyboard keyboard = Keyboard.current;
            if (keyboard == null)
            {
                return;
            }

            if (wiperTransition != null && wiperTransition.IsPlaying)
            {
                return;
            }

            if (wiperTransition != null && keyboard.tKey.wasPressedThisFrame)
            {
                wiperTransition.PlayTransition();
                return;
            }

            if (keyboard.spaceKey.wasPressedThisFrame)
            {
                _paused = !_paused;
            }

            if (keyboard.rKey.wasPressedThisFrame)
            {
                ResetRun();
            }

            float change = 0f;
            if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed)
            {
                change += 1f;
            }

            if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed)
            {
                change -= 1f;
            }

            if (Mathf.Abs(change) > 0.001f)
            {
                _targetSpeed = Mathf.Clamp(
                    _targetSpeed + change * speedChangeRate * Time.unscaledDeltaTime,
                    minSpeed,
                    maxSpeed);
            }
        }

        private void EnsureBuilt()
        {
            if (_built)
            {
                return;
            }

            if (curvedMaterial == null)
            {
                Shader shader = Shader.Find("EndlessSubway/CurvedUnlit");
                if (shader == null)
                {
                    Debug.LogError("EndlessSubwaySimulation needs the EndlessSubway/CurvedUnlit shader.", this);
                    return;
                }

                _ownedFallbackMaterial = new Material(shader)
                {
                    hideFlags = HideFlags.HideAndDontSave,
                };
                curvedMaterial = _ownedFallbackMaterial;
            }

            if (viewCamera == null)
            {
                viewCamera = Camera.main;
            }

            _cubeMesh = ExtractPrimitiveMesh(PrimitiveType.Cube);
            _cylinderMesh = ExtractPrimitiveMesh(PrimitiveType.Cylinder);
            _sphereMesh = ExtractPrimitiveMesh(PrimitiveType.Sphere);
            _jellyCubeMesh = CreateJellyCubeMesh(JellyCubeHeightSegments);
            _materialProperties = new MaterialPropertyBlock();

            _runtimeRoot = new GameObject("Runtime World").transform;
            _runtimeRoot.SetParent(transform, false);
            _runtimeRoot.localPosition = Vector3.zero;
            _runtimeRoot.localRotation = Quaternion.identity;
            _runtimeRoot.localScale = Vector3.one;

            for (int i = 0; i < chunkCount; i++)
            {
                _chunks.Add(BuildChunk(i));
            }

            _built = true;
            _recycledChunks = 0;
            _activeDecorationCount = 0;
            _activeGantryCount = 0;

            for (int i = 0; i < _chunks.Count; i++)
            {
                _chunks[i].absoluteIndex = long.MinValue;
            }

            UpdateChunks();
            ApplyArcParameters();
            StartJellyLoop();
        }

        private Mesh ExtractPrimitiveMesh(PrimitiveType primitiveType)
        {
            GameObject probe = GameObject.CreatePrimitive(primitiveType);
            probe.SetActive(false);
            Mesh mesh = probe.GetComponent<MeshFilter>().sharedMesh;
            Destroy(probe);
            return mesh;
        }

        private static Mesh CreateJellyCubeMesh(int heightSegments)
        {
            List<Vector3> vertices = new List<Vector3>();
            List<int> triangles = new List<int>();
            const float half = 0.5f;
            int rings = Mathf.Max(1, heightSegments);

            // Every face is described with du = screen-right and dv = screen-up when viewed from
            // outside. AddGridFace then emits clockwise triangles in the same order for all faces.
            AddGridFace(
                vertices, triangles,
                new Vector3(-half, -half, -half), Vector3.right, Vector3.up, 1, rings);
            AddGridFace(
                vertices, triangles,
                new Vector3(half, -half, half), Vector3.left, Vector3.up, 1, rings);
            AddGridFace(
                vertices, triangles,
                new Vector3(half, -half, -half), Vector3.forward, Vector3.up, 1, rings);
            AddGridFace(
                vertices, triangles,
                new Vector3(-half, -half, half), Vector3.back, Vector3.up, 1, rings);
            AddGridFace(
                vertices, triangles,
                new Vector3(-half, half, -half), Vector3.right, Vector3.forward, 1, 1);
            AddGridFace(
                vertices, triangles,
                new Vector3(-half, -half, half), Vector3.right, Vector3.back, 1, 1);

            Mesh mesh = new Mesh
            {
                name = "Jelly Unit Cube",
                hideFlags = HideFlags.HideAndDontSave,
            };
            mesh.SetVertices(vertices);
            mesh.SetTriangles(triangles, 0);
            mesh.RecalculateBounds();
            return mesh;
        }

        private static void AddGridFace(
            List<Vector3> vertices,
            List<int> triangles,
            Vector3 origin,
            Vector3 du,
            Vector3 dv,
            int columns,
            int rows)
        {
            int firstVertex = vertices.Count;
            int stride = columns + 1;
            for (int row = 0; row <= rows; row++)
            {
                float v = row / (float)rows;
                for (int column = 0; column <= columns; column++)
                {
                    float u = column / (float)columns;
                    vertices.Add(origin + du * u + dv * v);
                }
            }

            for (int row = 0; row < rows; row++)
            {
                for (int column = 0; column < columns; column++)
                {
                    int bottomLeft = firstVertex + row * stride + column;
                    int bottomRight = bottomLeft + 1;
                    int topLeft = bottomLeft + stride;
                    int topRight = topLeft + 1;
                    triangles.Add(bottomLeft);
                    triangles.Add(topLeft);
                    triangles.Add(topRight);
                    triangles.Add(bottomLeft);
                    triangles.Add(topRight);
                    triangles.Add(bottomRight);
                }
            }
        }

        private void ApplyArcParameters()
        {
            if (curvedMaterial == null)
            {
                return;
            }

            // The shader multiplies by depth^2 / 10000 (ahead) and x^2 / 100 (side). Exposing the
            // displacement at a familiar distance is much easier to tune than raw quadratic coefficients.
            Shader.SetGlobalVector(
                ArcParamsId,
                new Vector4(aheadBendAt100m / 10000f, sideBendAt10m / 100f, 0f, 0f));
            Shader.SetGlobalColor(FogColorId, fogColor);
            Shader.SetGlobalVector(FogRangeId, new Vector4(fogStart, fogEnd, 0f, 0f));
        }

        private void StartJellyLoop()
        {
            _jellyElapsed = 0f;
            _jellyStepIndex = 0;
            for (int i = 0; i < _jellyViews.Count; i++)
            {
                _jellyViews[i].ResetToRest();
            }

            // The loop opens on the compressed state: t=0 squash, t=0.5 left/right, t=1 squash...
            TriggerNextJellyStep();
        }

        private void AdvanceJelly(float deltaTime)
        {
            if (deltaTime <= 0f)
            {
                return;
            }

            // Split large Advance() calls at each trigger so the spring trajectory is the same no
            // matter how a frame or a test step was sliced. Update() itself always passes <= 0.1 s.
            float remaining = deltaTime;
            int guard = 0;
            while (remaining > 1e-6f && guard++ < 100000)
            {
                float untilTrigger = jellyStepInterval - _jellyElapsed;
                if (untilTrigger <= 1e-5f)
                {
                    _jellyElapsed = 0f;
                    TriggerNextJellyStep();
                    continue;
                }

                float step = Mathf.Min(remaining, untilTrigger);
                for (int i = 0; i < _jellyViews.Count; i++)
                {
                    _jellyViews[i].Advance(step);
                }

                _jellyElapsed += step;
                remaining -= step;
                if (jellyStepInterval - _jellyElapsed <= 1e-4f)
                {
                    _jellyElapsed = 0f;
                    TriggerNextJellyStep();
                }
            }
        }

        private void TriggerNextJellyStep()
        {
            int stepIndex = _jellyStepIndex;
            if ((stepIndex & 1) == 0)
            {
                for (int i = 0; i < _jellyViews.Count; i++)
                {
                    _jellyViews[i].Squash();
                }
            }
            else
            {
                // Right-side buildings swing left first; left-side buildings mirror the first swing.
                // The remaining swings alternate side-by-side every two steps.
                bool rightSideSwingsLeft = ((stepIndex >> 1) & 1) == 0;
                for (int i = 0; i < _jellyViews.Count; i++)
                {
                    JellyBuildingView view = _jellyViews[i];
                    bool swingsLeft = view.SideSign > 0f
                        ? rightSideSwingsLeft
                        : !rightSideSwingsLeft;
                    if (swingsLeft)
                    {
                        view.BounceLeft();
                    }
                    else
                    {
                        view.BounceRight();
                    }
                }
            }

            _jellyStepIndex = stepIndex + 1;
        }

        private void UpdateChunks()
        {
            if (!_built)
            {
                return;
            }

            double chunkPosition = _totalDistance / chunkLength;
            long firstIndex = (long)System.Math.Floor(chunkPosition) - 1;
            float minZ = float.PositiveInfinity;
            float maxZ = float.NegativeInfinity;

            for (int i = 0; i < _chunks.Count; i++)
            {
                long absoluteIndex = firstIndex + i;
                int ringSlot = PositiveMod(absoluteIndex, _chunks.Count);
                Chunk chunk = _chunks[ringSlot];

                float localZ = (float)((double)absoluteIndex * chunkLength - _totalDistance);
                Vector3 position = chunk.root.localPosition;
                position.x = 0f;
                position.y = 0f;
                position.z = localZ;
                chunk.root.localPosition = position;
                minZ = Mathf.Min(minZ, localZ);
                maxZ = Mathf.Max(maxZ, localZ);

                if (chunk.absoluteIndex != absoluteIndex)
                {
                    if (chunk.absoluteIndex != long.MinValue)
                    {
                        _recycledChunks++;
                    }

                    chunk.absoluteIndex = absoluteIndex;
                    DecorateChunk(chunk, absoluteIndex);
                }
            }

            _minChunkStartZ = minZ;
            _maxChunkStartZ = maxZ;
        }

        private static int PositiveMod(long value, int divisor)
        {
            int result = (int)(value % divisor);
            return result < 0 ? result + divisor : result;
        }

        private Chunk BuildChunk(int ringSlot)
        {
            Transform root = CreateChild("Chunk " + ringSlot.ToString("00"), _runtimeRoot);
            Chunk chunk = new Chunk { root = root };

            BuildTrackSurface(root);

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float sideSign = sideIndex == 0 ? -1f : 1f;
                for (int plotIndex = 0; plotIndex < 2; plotIndex++)
                {
                    int slot = sideIndex * 2 + plotIndex;
                    string label = (sideIndex == 0 ? "L" : "R") + plotIndex;
                    BuildingParts building = BuildBuilding(root, "Building " + label, sideSign);
                    BillboardParts billboard = BuildBillboard(root, "Billboard " + label);
                    building.root.SetActive(false);
                    billboard.root.SetActive(false);
                    chunk.buildings[slot] = building;
                    chunk.billboards[slot] = billboard;
                }

                chunk.lamps[sideIndex] = BuildLamp(root, "Lamp " + (sideIndex == 0 ? "L" : "R"), sideSign);
                chunk.lamps[sideIndex].root.SetActive(false);
            }

            chunk.gantry = BuildGantry(root);
            chunk.gantry.SetActive(false);
            return chunk;
        }

        private void BuildTrackSurface(Transform root)
        {
            float half = chunkLength * 0.5f;

            CreateBox(
                root,
                "Underlay",
                new Vector3(0f, -0.12f, half),
                new Vector3(8.9f, 0.16f, chunkLength),
                SubwayDemoStyle.TrackUnderlay);

            for (int lane = 0; lane < LaneCount; lane++)
            {
                float centerX = (lane - 1) * LaneSpacing;
                CreateBox(
                    root,
                    "Lane " + lane + " slab",
                    new Vector3(centerX, -0.04f, half),
                    new Vector3(LaneWidth, 0.08f, chunkLength),
                    SubwayDemoStyle.LaneSlabs[lane]);

                for (int sleeper = 0; sleeper < SleepersPerChunk; sleeper++)
                {
                    float z = (sleeper + 0.5f) * (chunkLength / SleepersPerChunk);
                    CreateBox(
                        root,
                        "Sleeper",
                        new Vector3(centerX, 0.03f, z),
                        new Vector3(1.72f, 0.06f, 0.32f),
                        SubwayDemoStyle.Sleeper);
                }

                for (int side = -1; side <= 1; side += 2)
                {
                    CreateBox(
                        root,
                        "Rail",
                        new Vector3(centerX + side * RailOffset, 0.085f, half),
                        new Vector3(0.075f, 0.09f, chunkLength),
                        SubwayDemoStyle.Rail);
                }
            }

            BuildLaneDashes(root);
            BuildSidewalks(root);
        }

        private void BuildLaneDashes(Transform root)
        {
            for (int divider = -1; divider <= 1; divider += 2)
            {
                float x = divider * LaneSpacing * 0.5f;
                for (int dash = 0; dash < DashCountPerDivider; dash++)
                {
                    float spacing = chunkLength / DashCountPerDivider;
                    float z = (dash + 0.5f) * spacing;
                    CreateBox(
                        root,
                        "Lane dash",
                        new Vector3(x, 0.007f, z),
                        new Vector3(0.045f, 0.014f, spacing * 0.56f),
                        SubwayDemoStyle.LaneDash);
                }
            }
        }

        private void BuildSidewalks(Transform root)
        {
            float half = chunkLength * 0.5f;

            // The horizontal joints are not decoration: a quadratic lateral bend is only visible when
            // the ground has vertices near where it bends. Three lanes and eight ground strips are
            // enough for the wide-angle demo.
            for (int side = -1; side <= 1; side += 2)
            {
                for (int strip = 0; strip < SidewalkBreaks.Length - 1; strip++)
                {
                    float x0 = SidewalkBreaks[strip];
                    float x1 = SidewalkBreaks[strip + 1];
                    CreateBox(
                        root,
                        "Sidewalk",
                        new Vector3(side * (x0 + x1) * 0.5f, -0.09f, half),
                        new Vector3(x1 - x0, 0.18f, chunkLength),
                        SubwayDemoStyle.Sidewalk);
                }

                CreateBox(
                    root,
                    "Curb",
                    new Vector3(side * (SidewalkInner + 0.09f), 0.12f, half),
                    new Vector3(0.18f, 0.24f, chunkLength),
                    SubwayDemoStyle.Curb);
                CreateBox(
                    root,
                    "Curb glow",
                    new Vector3(side * (SidewalkInner + 0.025f), 0.255f, half),
                    new Vector3(0.04f, 0.025f, chunkLength),
                    SubwayDemoStyle.CurbGlow);
            }
        }

        private BuildingParts BuildBuilding(Transform parent, string name, float sideSign)
        {
            Transform root = CreateChild(name, parent);
            BuildingParts parts = new BuildingParts { root = root.gameObject };

            parts.body = CreateBox(root, "Body", Vector3.zero, Vector3.one, Color.white).transform;
            parts.bodyRenderer = parts.body.GetComponent<Renderer>();
            parts.roof = CreateBox(root, "Roof cap", Vector3.zero, Vector3.one, Color.white).transform;
            parts.roofRenderer = parts.roof.GetComponent<Renderer>();
            parts.frontBandA = CreateBox(root, "Front band A", Vector3.zero, Vector3.one, Color.white).transform;
            parts.frontBandARenderer = parts.frontBandA.GetComponent<Renderer>();
            parts.frontBandB = CreateBox(root, "Front band B", Vector3.zero, Vector3.one, Color.white).transform;
            parts.frontBandBRenderer = parts.frontBandB.GetComponent<Renderer>();
            parts.sideBand = CreateBox(root, "Inner wall band", Vector3.zero, Vector3.one, Color.white).transform;
            parts.sideBandRenderer = parts.sideBand.GetComponent<Renderer>();

            Transform antenna = CreateChild("Roof antenna", root);
            parts.antennaRoot = antenna;
            CreateBox(
                antenna,
                "Mast",
                new Vector3(0f, 0.62f, 0f),
                new Vector3(0.045f, 1.24f, 0.045f),
                SubwayDemoStyle.Pole);
            GameObject beacon = CreateSphere(
                antenna,
                "Beacon",
                new Vector3(0f, 1.3f, 0f),
                new Vector3(0.15f, 0.15f, 0.15f),
                SubwayDemoStyle.Beacon);
            parts.beaconRenderer = beacon.GetComponent<Renderer>();

            // The primitive Cube only has vertices at its top and bottom rings. A height-weighted
            // rotation needs intermediate rings to read as a bend instead of a straight shear.
            parts.body.GetComponent<MeshFilter>().sharedMesh = _jellyCubeMesh;
            parts.sideBand.GetComponent<MeshFilter>().sharedMesh = _jellyCubeMesh;

            parts.jelly = root.gameObject.AddComponent<JellyBuildingView>();
            parts.jelly.Bind(root.GetComponentsInChildren<Renderer>(true), sideSign);
            _jellyViews.Add(parts.jelly);
            return parts;
        }

        private BillboardParts BuildBillboard(Transform parent, string name)
        {
            Transform root = CreateChild(name, parent);
            BillboardParts parts = new BillboardParts { root = root.gameObject };

            parts.panel = CreateBox(
                root, "Panel", Vector3.zero, Vector3.one, SubwayDemoStyle.BillboardFrame).transform;
            parts.screen = CreateBox(root, "Screen", Vector3.zero, Vector3.one, Color.white).transform;
            parts.screenRenderer = parts.screen.GetComponent<Renderer>();
            parts.legLeft = CreateBox(root, "Leg left", Vector3.zero, Vector3.one, SubwayDemoStyle.Pole).transform;
            parts.legRight = CreateBox(root, "Leg right", Vector3.zero, Vector3.one, SubwayDemoStyle.Pole).transform;
            parts.topCap = CreateBox(root, "Top cap", Vector3.zero, Vector3.one, Color.white).transform;
            parts.topCapRenderer = parts.topCap.GetComponent<Renderer>();

            for (int i = 0; i < 3; i++)
            {
                parts.bars[i] = CreateBox(
                    root,
                    "Text bar " + i,
                    Vector3.zero,
                    Vector3.one,
                    SubwayDemoStyle.BillboardText).transform;
                parts.barRenderers[i] = parts.bars[i].GetComponent<Renderer>();
            }

            return parts;
        }

        private LampParts BuildLamp(Transform parent, string name, float sideSign)
        {
            Transform root = CreateChild(name, parent);
            LampParts parts = new LampParts { root = root.gameObject };

            CreateBox(
                root,
                "Foot",
                new Vector3(0f, 0.08f, 0f),
                new Vector3(0.22f, 0.16f, 0.22f),
                SubwayDemoStyle.Pole);
            CreateCylinder(
                root,
                "Pole",
                new Vector3(0f, 2.2f, 0f),
                new Vector3(0.11f, 2.2f, 0.11f),
                SubwayDemoStyle.Pole);
            CreateBox(
                root,
                "Arm",
                new Vector3(-sideSign * 0.55f, 4.32f, 0f),
                new Vector3(1.15f, 0.065f, 0.075f),
                SubwayDemoStyle.Pole);
            GameObject bulb = CreateSphere(
                root,
                "Bulb",
                new Vector3(-sideSign * 1.08f, 4.25f, 0f),
                new Vector3(0.20f, 0.15f, 0.20f),
                SubwayDemoStyle.LampWarm);
            parts.bulbRenderer = bulb.GetComponent<Renderer>();
            return parts;
        }

        private GameObject BuildGantry(Transform parent)
        {
            Transform root = CreateChild("Gantry", parent);
            float z = chunkLength * 0.5f;

            for (int side = -1; side <= 1; side += 2)
            {
                CreateBox(
                    root,
                    "Gantry post",
                    new Vector3(side * 4.5f, 2.475f, z),
                    new Vector3(0.16f, 4.95f, 0.22f),
                    SubwayDemoStyle.GantrySteel);
            }

            CreateBox(
                root,
                "Gantry beam",
                new Vector3(0f, 5.06f, z),
                new Vector3(9.4f, 0.28f, 0.30f),
                SubwayDemoStyle.GantrySteel);
            CreateBox(
                root,
                "Gantry light",
                new Vector3(0f, 4.89f, z),
                new Vector3(8.3f, 0.055f, 0.09f),
                SubwayDemoStyle.GantryGlow);

            for (int lane = 0; lane < LaneCount; lane++)
            {
                float x = (lane - 1) * LaneSpacing;
                CreateSphere(
                    root,
                    "Gantry lane marker",
                    new Vector3(x, 4.8f, z - 0.17f),
                    new Vector3(0.22f, 0.12f, 0.22f),
                    SubwayDemoStyle.LampWarm);
            }

            return root.gameObject;
        }

        private void DecorateChunk(Chunk chunk, long absoluteIndex)
        {
            _activeDecorationCount -= chunk.activeDecorations;
            _activeGantryCount -= chunk.hasGantry ? 1 : 0;
            int activeDecorations = 0;

            for (int sideIndex = 0; sideIndex < 2; sideIndex++)
            {
                float sideSign = sideIndex == 0 ? -1f : 1f;
                for (int plotIndex = 0; plotIndex < 2; plotIndex++)
                {
                    int slot = sideIndex * 2 + plotIndex;
                    BuildingParts building = chunk.buildings[slot];
                    BillboardParts billboard = chunk.billboards[slot];
                    building.root.SetActive(false);
                    billboard.root.SetActive(false);

                    DeterministicRandom rng = MakeRandom(absoluteIndex, sideIndex, plotIndex, 0x51A7UL);
                    float roll = rng.NextFloat();

                    if (roll < BuildingProbability)
                    {
                        ApplyBuilding(building, sideSign, plotIndex, ref rng);
                        building.root.SetActive(true);
                        activeDecorations++;
                    }
                    else if (roll < BuildingProbability + BillboardProbabilityAfterBuilding)
                    {
                        ApplyBillboard(billboard, sideSign, plotIndex, ref rng);
                        billboard.root.SetActive(true);
                        activeDecorations++;
                    }
                }

                LampParts lamp = chunk.lamps[sideIndex];
                DeterministicRandom lampRng = MakeRandom(absoluteIndex, sideIndex, 2, 0x1A3FUL);
                bool hasLamp = lampRng.NextFloat() < LampProbability;
                lamp.root.SetActive(hasLamp);
                if (hasLamp)
                {
                    ApplyLamp(lamp, sideSign, ref lampRng);
                    activeDecorations++;
                }
            }

            bool hasGantry = absoluteIndex % GantryEvery == 0;
            chunk.gantry.SetActive(hasGantry);
            chunk.activeDecorations = activeDecorations;
            chunk.hasGantry = hasGantry;
            _activeDecorationCount += activeDecorations;
            _activeGantryCount += hasGantry ? 1 : 0;
        }

        private void ApplyBuilding(
            BuildingParts parts,
            float sideSign,
            int plotIndex,
            ref DeterministicRandom rng)
        {
            float width = rng.Range(2.8f, 4.2f);
            float height = plotIndex == 0 ? rng.Range(5.2f, 12.5f) : rng.Range(4.2f, 10.5f);
            float depth = rng.Range(3.2f, 4.0f);
            float lateral = SidewalkInner + 0.62f + width * 0.5f + rng.Range(0f, 0.9f);

            float zCenter;
            if (plotIndex == 0)
            {
                zCenter = rng.Range(0.55f + depth * 0.5f, 5.8f - depth * 0.5f);
            }
            else
            {
                zCenter = rng.Range(6.5f + depth * 0.5f, 11.7f - depth * 0.5f);
            }

            Transform root = parts.root.transform;
            root.localPosition = new Vector3(sideSign * lateral, 0f, zCenter);
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            Color bodyColor = SubwayDemoStyle.BuildingBodies[rng.NextIndex(SubwayDemoStyle.BuildingBodies.Length)];
            Color accent = SubwayDemoStyle.Accents[rng.NextIndex(SubwayDemoStyle.Accents.Length)];
            float windowBrightness = rng.Range(0.42f, 0.92f);
            Color windowColor = accent * windowBrightness;
            windowColor.a = 1f;

            // Sunk 4 cm so the ground/body joint never shows a hairline under the curved projection.
            float baseY = -0.04f;
            parts.body.localPosition = new Vector3(0f, baseY + height * 0.5f, 0f);
            parts.body.localScale = new Vector3(width, height, depth);
            SetColor(parts.bodyRenderer, bodyColor);

            parts.roof.localPosition = new Vector3(0f, baseY + height + 0.04f, 0f);
            parts.roof.localScale = new Vector3(width + 0.12f, 0.10f, depth + 0.12f);
            SetColor(parts.roofRenderer, Color.Lerp(bodyColor, Color.black, 0.45f));

            parts.frontBandA.localPosition = new Vector3(0f, baseY + height * 0.7f, -depth * 0.5f - 0.03f);
            parts.frontBandA.localScale = new Vector3(width * 0.66f, 0.15f, 0.04f);
            SetColor(parts.frontBandARenderer, windowColor);

            parts.frontBandB.localPosition = new Vector3(0f, baseY + height * 0.45f, -depth * 0.5f - 0.03f);
            parts.frontBandB.localScale = new Vector3(width * 0.42f, 0.11f, 0.04f);
            SetColor(parts.frontBandBRenderer, accent);

            parts.sideBand.localPosition = new Vector3(
                -sideSign * (width * 0.5f + 0.03f),
                baseY + height * 0.55f,
                0f);
            parts.sideBand.localScale = new Vector3(0.04f, height * 0.46f, depth * 0.56f);
            SetColor(parts.sideBandRenderer, windowColor);

            bool hasAntenna = height > 7.5f && rng.NextFloat() < 0.65f;
            parts.antennaRoot.gameObject.SetActive(hasAntenna);
            if (hasAntenna)
            {
                parts.antennaRoot.localPosition = new Vector3(0f, baseY + height + 0.09f, 0f);
                SetColor(parts.beaconRenderer, SubwayDemoStyle.Beacon * rng.Range(0.7f, 1.15f));
            }

            // Must follow every SetColor call: Configure recaptures each renderer's colour block and
            // adds the per-building matrices, shape and lean without discarding _BaseColor.
            parts.jelly.Configure(height, sideSign);
        }

        private void ApplyBillboard(
            BillboardParts parts,
            float sideSign,
            int plotIndex,
            ref DeterministicRandom rng)
        {
            float screenWidth = rng.Range(2.45f, 2.95f);
            float screenHeight = rng.Range(1.15f, 1.45f);
            float centerY = rng.Range(2.95f, 4.25f);
            float xCenter = sideSign * rng.Range(6.78f, 7.55f);
            float zCenter = plotIndex == 0 ? rng.Range(1.1f, 3.9f) : rng.Range(8.0f, 10.9f);
            float yaw = sideSign * rng.Range(-10f, 10f);

            Transform root = parts.root.transform;
            root.localPosition = new Vector3(xCenter, 0f, zCenter);
            root.localRotation = Quaternion.Euler(0f, yaw, 0f);
            root.localScale = Vector3.one;

            Color accent = SubwayDemoStyle.Accents[rng.NextIndex(SubwayDemoStyle.Accents.Length)];
            Color screenColor = accent * rng.Range(0.30f, 0.48f);
            screenColor.a = 1f;

            float panelWidth = screenWidth + 0.26f;
            float panelHeight = screenHeight + 0.24f;
            float panelBottom = centerY - panelHeight * 0.5f;
            float legHeight = panelBottom + 0.05f;
            float legInset = screenWidth * 0.31f;

            parts.panel.localPosition = new Vector3(0f, centerY, 0f);
            parts.panel.localScale = new Vector3(panelWidth, panelHeight, 0.16f);

            parts.screen.localPosition = new Vector3(0f, centerY, -0.091f);
            parts.screen.localScale = new Vector3(screenWidth, screenHeight, 0.022f);
            SetColor(parts.screenRenderer, screenColor);

            parts.legLeft.localPosition = new Vector3(-legInset, legHeight * 0.5f, 0.025f);
            parts.legLeft.localScale = new Vector3(0.11f, legHeight, 0.13f);
            parts.legRight.localPosition = new Vector3(legInset, legHeight * 0.5f, 0.025f);
            parts.legRight.localScale = new Vector3(0.11f, legHeight, 0.13f);

            float capY = centerY + panelHeight * 0.5f + 0.035f;
            parts.topCap.localPosition = new Vector3(0f, capY, 0f);
            parts.topCap.localScale = new Vector3(panelWidth + 0.10f, 0.06f, 0.20f);
            SetColor(parts.topCapRenderer, accent);

            float left = -screenWidth * 0.5f + 0.20f;
            float[] rowFactors = { 0.24f, 0.0f, -0.24f };
            for (int i = 0; i < 3; i++)
            {
                float barWidth = screenWidth * rng.Range(0.25f, 0.62f);
                parts.bars[i].localPosition = new Vector3(
                    left + barWidth * 0.5f,
                    centerY + screenHeight * rowFactors[i],
                    -0.107f);
                parts.bars[i].localScale = new Vector3(barWidth, 0.075f, 0.012f);
                SetColor(
                    parts.barRenderers[i],
                    Color.Lerp(SubwayDemoStyle.BillboardText, accent, i == 0 ? 0.22f : 0.05f));
            }
        }

        private void ApplyLamp(LampParts parts, float sideSign, ref DeterministicRandom rng)
        {
            Transform root = parts.root.transform;
            root.localPosition = new Vector3(
                sideSign * rng.Range(4.72f, 4.95f),
                0f,
                rng.Range(0.55f, 11.45f));
            root.localRotation = Quaternion.identity;
            root.localScale = Vector3.one;

            Color bulbColor = rng.NextFloat() < 0.78f
                ? SubwayDemoStyle.LampWarm
                : SubwayDemoStyle.LampCool;
            bulbColor *= rng.Range(0.80f, 1.15f);
            bulbColor.a = 1f;
            SetColor(parts.bulbRenderer, bulbColor);
        }

        private DeterministicRandom MakeRandom(
            long absoluteIndex,
            int sideIndex,
            int channel,
            ulong salt)
        {
            ulong hash = (ulong)(uint)seed;
            hash = DeterministicHash.Mix(hash ^ (ulong)absoluteIndex * 0xBF58476D1CE4E5B9UL);
            hash = DeterministicHash.Mix(
                hash ^ (ulong)(sideIndex + 1) * 0x94D049BB133111EBUL ^
                (ulong)(channel + 1) * 0x9E3779B97F4A7C15UL ^
                salt);
            return new DeterministicRandom(hash);
        }

        private Transform CreateChild(string name, Transform parent)
        {
            GameObject child = new GameObject(name);
            child.transform.SetParent(parent, false);
            return child.transform;
        }

        private GameObject CreateBox(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject instance = CreateRendererObject(parent, name, _cubeMesh);
            instance.transform.localPosition = localPosition;
            instance.transform.localScale = localScale;
            SetColor(instance.GetComponent<Renderer>(), color);
            return instance;
        }

        private GameObject CreateCylinder(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject instance = CreateRendererObject(parent, name, _cylinderMesh);
            instance.transform.localPosition = localPosition;
            instance.transform.localScale = localScale;
            SetColor(instance.GetComponent<Renderer>(), color);
            return instance;
        }

        private GameObject CreateSphere(
            Transform parent,
            string name,
            Vector3 localPosition,
            Vector3 localScale,
            Color color)
        {
            GameObject instance = CreateRendererObject(parent, name, _sphereMesh);
            instance.transform.localPosition = localPosition;
            instance.transform.localScale = localScale;
            SetColor(instance.GetComponent<Renderer>(), color);
            return instance;
        }

        private GameObject CreateRendererObject(Transform parent, string name, Mesh mesh)
        {
            GameObject instance = new GameObject(name);
            instance.transform.SetParent(parent, false);
            MeshFilter meshFilter = instance.AddComponent<MeshFilter>();
            meshFilter.sharedMesh = mesh;
            MeshRenderer meshRenderer = instance.AddComponent<MeshRenderer>();
            meshRenderer.sharedMaterial = curvedMaterial;
            meshRenderer.shadowCastingMode = ShadowCastingMode.Off;
            meshRenderer.receiveShadows = false;
            meshRenderer.lightProbeUsage = LightProbeUsage.Off;
            meshRenderer.reflectionProbeUsage = ReflectionProbeUsage.Off;
            return instance;
        }

        private void SetColor(Renderer renderer, Color color)
        {
            _materialProperties.Clear();
            _materialProperties.SetColor(BaseColorId, color);
            renderer.SetPropertyBlock(_materialProperties);
        }

        private void OnGUI()
        {
            if (!showHud || !_built || IsHudSuppressedByTransition)
            {
                return;
            }

            EnsureHudStyles();

            // Portrait phones are width-constrained: keep the 552-unit wide HUD inside 576 units of
            // design width, while still scaling down on short landscape-ish editor viewports.
            float uiScale = Mathf.Clamp(
                Mathf.Min(Screen.width / 576f, Screen.height / 720f),
                0.5f,
                2f);
            Matrix4x4 previousMatrix = GUI.matrix;
            Color previousColor = GUI.color;
            GUI.matrix = Matrix4x4.Scale(new Vector3(uiScale, uiScale, 1f));

            Rect panel = new Rect(24f, 22f, 528f, 146f);
            GUI.color = new Color(0.018f, 0.022f, 0.055f, 0.82f);
            GUI.DrawTexture(panel, Texture2D.whiteTexture);
            GUI.color = new Color(0.78f, 0.32f, 0.58f, 1f);
            GUI.DrawTexture(new Rect(24f, 22f, 5f, 146f), Texture2D.whiteTexture);
            GUI.color = Color.white;

            GUI.Label(new Rect(44f, 31f, 490f, 26f), "DUSK LINE  /  ENDLESS SUBWAY", _titleStyle);
            GUI.Label(
                new Rect(44f, 60f, 490f, 24f),
                "DISTANCE  " + _totalDistance.ToString("0") + " m      SPEED  " + _speed.ToString("0.0") + " m/s",
                _statStyle);
            GUI.Label(
                new Rect(44f, 84f, 490f, 22f),
                "RING  " + _chunks.Count + " x " + chunkLength.ToString("0") + " m      WRAPPED  " + _recycledChunks,
                _smallStyle);
            GUI.Label(
                new Rect(44f, 106f, 490f, 22f),
                "ARC  ahead " + aheadBendAt100m.ToString("0.0") + " m @ 100 m  /  side " +
                sideBendAt10m.ToString("0.00") + " m @ 10 m",
                _smallStyle);
            GUI.Label(
                new Rect(44f, 132f, 490f, 22f),
                "PROPS  " + _activeDecorationCount + "      GANTRIES  " + _activeGantryCount,
                _smallStyle);

            GUI.color = new Color(0.018f, 0.022f, 0.055f, 0.72f);
            GUI.DrawTexture(new Rect(24f, Screen.height / uiScale - 52f, 440f, 30f), Texture2D.whiteTexture);
            GUI.color = new Color(0.86f, 0.88f, 0.97f, 0.92f);
            GUI.Label(
                new Rect(38f, Screen.height / uiScale - 48f, 420f, 22f),
                "W / S   speed      SPACE   pause      R   reset      T   wipe",
                _keyStyle);

            if (_paused)
            {
                GUI.color = new Color(1f, 0.68f, 0.80f, 1f);
                GUI.Label(
                    new Rect(0f, Screen.height / uiScale * 0.24f, Screen.width / uiScale, 42f),
                    "PAUSED",
                    _pausedStyle);
            }

            GUI.matrix = previousMatrix;
            GUI.color = previousColor;
        }

        private void EnsureHudStyles()
        {
            if (_titleStyle != null)
            {
                return;
            }

            _titleStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 15,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
            };
            _titleStyle.normal.textColor = new Color(1f, 0.88f, 0.72f, 1f);

            _statStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 16,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleLeft,
            };
            _statStyle.normal.textColor = new Color(0.82f, 0.94f, 1f, 1f);

            _smallStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 12,
                alignment = TextAnchor.MiddleLeft,
            };
            _smallStyle.normal.textColor = new Color(0.72f, 0.74f, 0.9f, 1f);

            _keyStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 11,
                alignment = TextAnchor.MiddleLeft,
            };
            _keyStyle.normal.textColor = new Color(0.86f, 0.88f, 0.97f, 0.92f);

            _pausedStyle = new GUIStyle(GUI.skin.label)
            {
                fontSize = 30,
                fontStyle = FontStyle.Bold,
                alignment = TextAnchor.MiddleCenter,
            };
            _pausedStyle.normal.textColor = new Color(1f, 0.68f, 0.80f, 1f);
        }

        private sealed class Chunk
        {
            public Transform root;
            public long absoluteIndex = long.MinValue;
            public int activeDecorations;
            public bool hasGantry;
            public readonly BuildingParts[] buildings = new BuildingParts[4];
            public readonly BillboardParts[] billboards = new BillboardParts[4];
            public readonly LampParts[] lamps = new LampParts[2];
            public GameObject gantry;
        }

        private sealed class BuildingParts
        {
            public GameObject root;
            public JellyBuildingView jelly;
            public Transform body;
            public Renderer bodyRenderer;
            public Transform roof;
            public Renderer roofRenderer;
            public Transform frontBandA;
            public Renderer frontBandARenderer;
            public Transform frontBandB;
            public Renderer frontBandBRenderer;
            public Transform sideBand;
            public Renderer sideBandRenderer;
            public Transform antennaRoot;
            public Renderer beaconRenderer;
        }

        private sealed class BillboardParts
        {
            public GameObject root;
            public Transform panel;
            public Transform screen;
            public Renderer screenRenderer;
            public Transform legLeft;
            public Transform legRight;
            public Transform topCap;
            public Renderer topCapRenderer;
            public readonly Transform[] bars = new Transform[3];
            public readonly Renderer[] barRenderers = new Renderer[3];
        }

        private sealed class LampParts
        {
            public GameObject root;
            public Renderer bulbRenderer;
        }
    }
}
