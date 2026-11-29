using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds : MonoBehaviour {
    private const float CellSize = 2.7f;
    private const float PanelWidth = 240f;
    private const float RampLowEdge = 0.24f * CellSize / 2f;
    private const float RampRise = 0.54f * CellSize / 2f;
    private const int ObstacleLayer = 2;
    private static readonly Vector3 CameraOffset = new Vector3(0f, 7.5f, -17f);
    private static readonly string[] ModelNames = {
        "block-grass", "block-grass-large-slope", "barrel", "crate", "poles", "trap-spikes", "brick"
    };
    private const int SectionRows = 5;
    private const int SideColumn = 2;

    private enum Piece { Grass, Ramp, Barrel, Crate, Posts, Spikes, Wall, Bridge, Chicane, Terrace, Runway, Saw, Barrier, Gap }

    [System.Serializable]
    private class PrefabOption {
        public GameObject prefab;
        public string displayName;
        public Texture2D thumbnail;
    }

    [Tooltip("Drag project prefabs here to add them to the obstacle menu.")]
    [SerializeField] private List<PrefabOption> customPrefabs = new List<PrefabOption>();

    private readonly HashSet<Collider> trackColliders = new HashSet<Collider>();
    private PrefabOption selectedPrefab;

    private readonly Dictionary<Vector2Int, float> tileHeights = new Dictionary<Vector2Int, float>();
    private readonly HashSet<Vector2Int> obstacles = new HashSet<Vector2Int>();
    private readonly GameObject[] models = new GameObject[ModelNames.Length];
    private readonly Texture2D[] icons = new Texture2D[ModelNames.Length];

    [Header("Scene Layout")]
    [SerializeField] private Transform startingPlatform;
    [SerializeField] private Camera sceneCamera;
    [SerializeField] private BarnBackdrop sceneBackdrop;
    [SerializeField] private GameObject pogoPlayerPrefab;
    [SerializeField] private Font menuFont;
    [SerializeField] private CharacterDatabase characterDatabase;
    private CharacterSelectionUI characterSelection;
    private CharacterSelectionUI characterSelectionPlayer2;
    private CharacterSelectionUI activeCharacterSelection;
    private GUISkin menuSkin;
    private GUIStyle menuHeading;

    private enum RoundPhase { Menu, Countdown, Riding, RoundSummary, Choosing, Placing, Won, SelectingCharacter }
    private RoundPhase phase;
    private GameObject rider;
    private GameObject riderPlayer2;
    private Camera player2Camera;
    private InputAction[] playerMoveActions;
    private InputAction[] playerJumpActions;
    private int wallQuarterTurns;
    private bool IsWallSelected => selectedPrefab == null && selectedPiece == Piece.Wall;
    private Vector3 spawnPoint;
    private Vector3 previousRiderPosition;
    private readonly HashSet<Vector2Int> hazardCells = new HashSet<Vector2Int>();
    private BarnBackdrop backdrop;
    private bool riderInWater;
    private bool player2InWater;
    private Vector3 previousPlayer2Position;
    private readonly int[] respawnsRemaining = { 1, 1 };
    private readonly bool[] playerFinishedRound = new bool[2];
    private int builderPlayerIndex;
    private float buildTurnSeconds = 18f;
    private float buildTurnRemaining;
    private float countdownRemaining;
    private float summaryRemaining;
    private Quaternion buildCameraRotation;
    private int firstRow = -(SectionRows / 2);
    private readonly List<(Piece piece, PrefabOption custom)> offers = new List<(Piece, PrefabOption)>();

    private Camera mapCamera;
    private Vector3 cameraOffset = CameraOffset;
    private int courseColumn;
    private Transform pieces;
    private GameObject preview;
    private Material modelMaterial;
    private Material previewMaterial;
    private Vector2 menuScroll;
    private Vector2Int selectedCell;
    private Vector3 viewCenter;
    private Piece selectedPiece;
    private int round = 1;
    private int nextRow = -(SectionRows / 2);
    private float nextHeight;
    private Vector3 hoverPosition;
    private Quaternion hoverRotation = Quaternion.identity;
    private bool validPlacement;

    private bool placedThisRound;

    private bool IsPlatformSelected => IsPlatform(selectedPiece, selectedPrefab);
    private bool PlacementComplete => sectionAddedThisRound ||
        obstaclePlacements >= (flagGroup == null ? 1 : ObstaclePlacementLimit);

    private static bool IsPlatform(Piece piece, PrefabOption option = null) {
        return option != null ? IsPlatformPrefab(option.prefab) : System.Array.IndexOf(Blueprints, piece) >= 0;
    }

    private float MenuWidth => Mathf.Min(PanelWidth, Screen.width * 0.4f);

    private string player1Name = "Player 1";
    private string player2Name = "Player 2";

    public string Player1Name {
        get { return player1Name; }
        set {
            if (!string.IsNullOrWhiteSpace(value))
                player1Name = value.Trim();
        }
    }

    public string Player2Name {
        get { return player2Name; }
        set {
            if (!string.IsNullOrWhiteSpace(value))
                player2Name = value.Trim();
        }
    }

    private string player1NameInput = "Player 1";
    private string player2NameInput = "Player 2";

    private void Start() {
        for (int i = 0; i < ModelNames.Length; i++) {
            models[i] = i == (int)Piece.Spikes ? Resources.Load<GameObject>("BarnCourse/Dungeon/trap")
                : Resources.Load<GameObject>("BarnPieces/Models/" + ModelNames[i]);
            if (models[i] == null) {
                Debug.LogError("Missing Barn Build Sandbox asset: " + ModelNames[i], this);
                enabled = false;
                return;
            }
        }

        for (int i = 0; i < ModelNames.Length; i++)
            icons[i] = i == (int)Piece.Spikes ? Resources.Load<Texture2D>("BarnCourse/Dungeon/Previews/trap") : Resources.Load<Texture2D>("BarnPieces/Icons/" + ModelNames[i]);

        Shader shader = Shader.Find("Pogo Barn/Cartoon Lit") ?? Shader.Find("Universal Render Pipeline/Lit");
        modelMaterial = new Material(shader) { mainTexture = Resources.Load<Texture2D>("BarnPieces/colormap") };
        previewMaterial = new Material(shader);
        pieces = new GameObject("Map Pieces").transform;
        pieces.SetParent(transform);

        if (sceneCamera != null) {
            mapCamera = sceneCamera;
            cameraOffset = mapCamera.transform.position;
        }
        else {
            CreateCameraAndLight();
        }

        if (startingPlatform != null && startingPlatform.childCount > 0)
            RegisterStartingPlatform();
        else
            AppendSection(Piece.Grass);

        backdrop = sceneBackdrop != null ? sceneBackdrop : gameObject.AddComponent<BarnBackdrop>();
        backdrop.Build(modelMaterial, mapCamera);
        LoadTaggedBuildPrefabs();
        buildCameraRotation = mapCamera.transform.rotation;
        Choose(Piece.Grass);
        if (pogoPlayerPrefab != null) {
            characterSelection = gameObject.AddComponent<CharacterSelectionUI>();
            characterSelection.Initialize(characterDatabase, pogoPlayerPrefab, PhotographCharacter, 0);
            characterSelectionPlayer2 = gameObject.AddComponent<CharacterSelectionUI>();
            characterSelectionPlayer2.Initialize(characterDatabase, pogoPlayerPrefab, PhotographCharacter, 1);
            activeCharacterSelection = characterSelection;
            playerMoveActions = new[] { CreateMoveAction(0), CreateMoveAction(1) };
            playerJumpActions = new[] {
                new InputAction("Jump P1", InputActionType.Button, "<Keyboard>/space"),
                new InputAction("Jump P2", InputActionType.Button, "<Keyboard>/enter")
            };
            SetupCourse();
        }
        else
            phase = RoundPhase.Placing;
    }

    private void RegisterStartingPlatform() {
        courseColumn = Mathf.RoundToInt(startingPlatform.position.x / CellSize);
        nextRow = int.MinValue;
        firstRow = int.MaxValue;
        foreach (Transform tile in startingPlatform) {
            if (!tile.gameObject.activeInHierarchy)
                continue;

            Vector3 position = tile.position;
            var cell = new Vector2Int(Mathf.RoundToInt(position.x / CellSize),
                                      Mathf.RoundToInt(position.z / CellSize));
            tile.position = CellPosition(cell, position.y);
            tileHeights[cell] = position.y;
            firstRow = Mathf.Min(firstRow, cell.y);
            RegisterTrackTile(tile.gameObject);

            if (cell.y >= nextRow) {
                nextRow = cell.y + 1;
                nextHeight = position.y;
            }
        }

        if (nextRow == int.MinValue) {
            nextRow = -(SectionRows / 2);
            firstRow = nextRow;
            AppendSection(Piece.Grass);
        }
    }

    private void Update() {
        if (mapCamera == null || preview == null)
            return;

        foreach (Transform blade in sawBlades)
            if (blade) blade.Rotate(0f, 0f, 390f * Time.deltaTime, Space.Self);

        if (phase == RoundPhase.Menu || phase == RoundPhase.Won || phase == RoundPhase.SelectingCharacter) {
            mapCamera.rect = new Rect(0f, 0f, 1f, 1f);
            if (player2Camera != null) player2Camera.enabled = false;
            return;
        }

        if (phase == RoundPhase.Countdown || phase == RoundPhase.Riding) {
            bool splitView = rider != null && riderPlayer2 != null;
            mapCamera.rect = splitView ? new Rect(0f, 0f, 0.5f, 1f) : new Rect(0f, 0f, 1f, 1f);

            if (player2Camera != null) {
                player2Camera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
                player2Camera.enabled = splitView;
            }

            if (phase == RoundPhase.Countdown) {
                countdownRemaining -= Time.deltaTime;

                if (countdownRemaining <= 0f) {
                    phase = RoundPhase.Riding;
                    foreach (InputAction action in playerMoveActions) action.Enable();
                    foreach (InputAction action in playerJumpActions) action.Enable();
                }

                return;
            }

            runTime += Time.deltaTime;
            UpdateRider(0);

            if (phase == RoundPhase.Riding)
                UpdateRider(1);

            return;
        }

        if (phase == RoundPhase.RoundSummary) {
            mapCamera.rect = new Rect(0f, 0f, 1f, 1f);
            if (player2Camera != null) player2Camera.enabled = false;

            summaryRemaining -= Time.deltaTime;

            if (summaryRemaining <= 0f)
                BeginBuilderTurn(0);

            return;
        }

        if (phase == RoundPhase.Choosing || phase == RoundPhase.Placing) {
            buildTurnRemaining -= Time.deltaTime;

            if (buildTurnRemaining <= 0f) {
                AdvanceBuilderTurn();
                return;
            }
        }

        mapCamera.rect = new Rect(0f, 0f, 1f, 1f);

        if (player2Camera != null)
            player2Camera.enabled = false;

        MoveCamera();

        if (phase != RoundPhase.Placing)
            return;

        if (IsWallSelected && Keyboard.current != null && Keyboard.current.rKey.wasPressedThisFrame)
            wallQuarterTurns = (wallQuarterTurns + 1) % 4;

        Mouse mouse = Mouse.current;
        bool pointerOverMap = mouse != null && mapCamera.pixelRect.Contains(mouse.position.ReadValue());
        validPlacement = false;
        if (pointerOverMap) {
            Ray ray = mapCamera.ScreenPointToRay(mouse.position.ReadValue());
            UpdatePlacement(ray);
            if (mouse.leftButton.wasPressedThisFrame && !placedThisRound && validPlacement) {
                PlacePiece();
                if (phase != RoundPhase.Placing)
                    return;
            }
        }

        preview.SetActive(pointerOverMap && !PlacementComplete);
        preview.transform.SetPositionAndRotation(hoverPosition + hoverRotation * Vector3.up * 0.035f, hoverRotation);
        previewMaterial.color = validPlacement ? new Color(0.28f, 0.88f, 0.36f) : new Color(0.94f, 0.18f, 0.16f);
    }

    private void LateUpdate() {
        if (phase == RoundPhase.Choosing) LoadPiecePhotos();
        if (phase == RoundPhase.Riding && mapCamera != null) {
            if (rider != null && riderPlayer2 != null) {
                FollowRider(0, false);
                FollowRider(1, false);
            }
            else if (rider != null)
                FollowRider(0, false, mapCamera);
            else if (riderPlayer2 != null)
                FollowRider(1, false, mapCamera);
        }
    }

    private void UpdatePlacement(Ray ray) {
        if (IsPlatformSelected) {
            hoverPosition = CellPosition(new Vector2Int(courseColumn, nextRow), nextHeight);
            hoverRotation = Quaternion.identity;
            Vector3 center = hoverPosition + new Vector3(0f, 0.35f, CellSize * (SectionRows - 1) * 0.5f);
            Vector3 size = new Vector3(CellSize * (SideColumn * 2 + 1), 0.8f, CellSize * SectionRows);
            validPlacement = new Bounds(center, size).IntersectRay(ray);
            return;
        }

        bool hitTrack = RaycastTrack(ray, 300f, out RaycastHit hit);
        var gridPlane = new Plane(Vector3.up, Vector3.up * viewCenter.y);
        float distance = 0f;
        if (!hitTrack && !gridPlane.Raycast(ray, out distance))
            return;
        Vector3 point = hitTrack ? hit.point : ray.GetPoint(distance);
        selectedCell = new Vector2Int(Mathf.RoundToInt(point.x / CellSize),
                                      Mathf.RoundToInt(point.z / CellSize));
        hoverPosition = CellPosition(selectedCell, point.y);
        hoverRotation = Quaternion.identity;

        if (!hitTrack || !tileHeights.TryGetValue(selectedCell, out float height))
            return;

        Vector3 aboveCenter = CellPosition(selectedCell, height + 2f);
        if (RaycastTrack(new Ray(aboveCenter, Vector3.down), 3f, out RaycastHit surface)) {
            hoverPosition = surface.point;
            hoverRotation = Quaternion.FromToRotation(Vector3.up, surface.normal);
            if (IsWallSelected)
                hoverRotation *= Quaternion.Euler(0f, wallQuarterTurns * 90f, 0f);
            validPlacement = hit.normal.y > 0.5f && !obstacles.Contains(selectedCell);
        }
    }

    private bool RaycastTrack(Ray ray, float distance, out RaycastHit hit) {
        if (!Physics.Raycast(ray, out hit, distance, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
            return false;
        if (trackColliders.Contains(hit.collider))
            return true;

        float nearest = float.PositiveInfinity;
        foreach (RaycastHit candidate in Physics.RaycastAll(ray, distance, Physics.DefaultRaycastLayers,
                                                            QueryTriggerInteraction.Ignore)) {
            if (candidate.distance < nearest && trackColliders.Contains(candidate.collider)) {
                hit = candidate;
                nearest = candidate.distance;
            }
        }

        return nearest < float.PositiveInfinity;
    }

    private void ChoosePrefab(PrefabOption option) {
        selectedPrefab = option;
        wallQuarterTurns = 0;
        if (IsPlatformSelected) {
            SetPreview(CreateCustomPlatform(option.prefab, false, false));
            return;
        }

        var ghost = new GameObject("Prefab Preview");
        CopyModelForPreview(option.prefab.transform, ghost.transform);
        AlignModelBottom(ghost);
        SetPreview(ghost);
    }

    private void Choose(Piece piece) {
        selectedPrefab = null;
        wallQuarterTurns = 0;
        selectedPiece = piece;
        SetPreview(IsPlatformSelected ? CreateSection(piece, previewMaterial, false) : CreateObstacle(piece, previewMaterial));
    }

    private void SetPreview(GameObject newPreview) {
        if (preview != null) {
            preview.SetActive(false);
            Destroy(preview);
        }

        preview = newPreview;
        preview.name = "Placement Preview";
        preview.transform.SetParent(transform);
        preview.SetActive(false);
    }

    private void PlacePiece() {
        if (PlacementComplete || (!IsPlatformSelected && obstacles.Contains(selectedCell)))
            return;

        bool placedSection = IsPlatformSelected;
        if (placedSection) {
            if (selectedPrefab == null) AppendSection(selectedPiece);
            else AppendCustomPlatform(selectedPrefab.prefab);
            sectionAddedThisRound = true;
            if (flagGroup != null) AddCourseFlag();
            FocusFront();
        }
        else if (selectedPrefab != null) {
            PlacePrefab(selectedPrefab.prefab);
            obstacles.Add(selectedCell);
        }
        else {
            GameObject instance = CreateObstacle(selectedPiece, modelMaterial);
            instance.transform.SetParent(pieces);
            bool hazard = selectedPiece == Piece.Spikes || selectedPiece == Piece.Saw;
            instance.layer = hazard ? ObstacleLayer : 0;
            if (!hazard) instance.AddComponent<PogoSurface>();
            Bounds bounds = GetBounds(instance);
            BoxCollider collider = instance.AddComponent<BoxCollider>();
            collider.center = bounds.center - instance.transform.position;
            collider.size = bounds.size;
            instance.transform.SetPositionAndRotation(hoverPosition, hoverRotation);
            obstacles.Add(selectedCell);
            if (selectedPiece == Piece.Spikes || selectedPiece == Piece.Saw) hazardCells.Add(selectedCell);
        }

        if (placedSection) {
            placedThisRound = true;
            AdvanceBuilderTurn();
            return;
        }

        obstaclePlacements++;
        placedThisRound = obstaclePlacements >= ObstaclePlacementLimit;
        if (placedThisRound)
            AdvanceBuilderTurn();
    }

    private void FocusFront() {
        viewCenter = new Vector3(courseColumn * CellSize, nextHeight, (nextRow - 1) * CellSize);
    }

    private void OnDestroy() {
        if (playerMoveActions != null)
            foreach (InputAction action in playerMoveActions) action?.Dispose();
        if (playerJumpActions != null)
            foreach (InputAction action in playerJumpActions) action?.Dispose();
        Destroy(modelMaterial);
        Destroy(menuSkin);
        ClearPiecePhotos();
        Destroy(courseParticleMaterial);
        Destroy(dungeonMaterial);
        Destroy(sawMaterial);
        Destroy(sawMesh);
        Destroy(previewMaterial);
    }
}
