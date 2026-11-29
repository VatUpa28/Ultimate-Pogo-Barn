using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;

public partial class BarnBuildRounds {
    private readonly List<Vector3> courseFlags = new List<Vector3>();
    private readonly HashSet<int>[] reachedFlags = { new HashSet<int>(), new HashSet<int>() };
    private readonly List<int> checkpointFirstPlayers = new List<int>();
    private readonly List<Transform> sawBlades = new List<Transform>();
    private Transform flagGroup;
    private readonly List<Transform> checkpointMarkers = new List<Transform>();
    private ParticleSystem courseParticles;
    private Material courseParticleMaterial;
    private Texture2D menuButton;
    private Texture2D menuHover;
    private Texture2D courseCursor;
    private readonly int[] scores = new int[2];
    private int winningPlayer = -1;
    private int firstPlayerAtEnd = -1;
    private float runTime;
    private float noticeUntil;
    private string notice;
    private bool checkpointNotice;
    private float buildYaw;
    private float buildPitch;
    private float buildZoom = 1f;
    private bool sectionAddedThisRound;
    private bool initialBuildPending;
    private const int ObstaclePlacementLimit = 3;
    private const int WinningScore = 2000;
    private int obstaclePlacements;

    private static readonly Piece[] Blueprints = {
        Piece.Grass, Piece.Ramp, Piece.Bridge, Piece.Chicane, Piece.Terrace, Piece.Runway, Piece.Gap
    };

    private string PlayerName(int index) {
        return index == 0 ? Player1Name : Player2Name;
    }

    private void SetupCourse() {
        if (hazardEffect == null)
            hazardEffect = Resources.Load<ObstacleEffect>("BarnCourse/Effects/RespawnEffect");
        menuButton = Resources.Load<Texture2D>("BarnCourse/UI/button_rectangle_depth_flat");
        menuHover = Resources.Load<Texture2D>("BarnCourse/UI/button_rectangle_depth_gloss");
        courseCursor = Resources.Load<Texture2D>("BarnCourse/Cursor/pointer_a");
        if (courseCursor) Cursor.SetCursor(courseCursor, Vector2.zero, CursorMode.Auto);
        var flags = new GameObject("Course Flags");
        flags.transform.SetParent(transform, false);
        flagGroup = flags.transform;
        AddCourseFlag();
        phase = RoundPhase.Menu;
    }

    private void AddCourseFlag() {
        var position = CellPosition(new Vector2Int(courseColumn, nextRow - 1), nextHeight);
        int index = courseFlags.Count;
        courseFlags.Add(position);
        checkpointFirstPlayers.Add(-1);
        var marker = new GameObject("Checkpoint " + (index + 1));
        marker.transform.SetParent(flagGroup, false);
        marker.transform.position = position;
        checkpointMarkers.Add(marker.transform);
        ShowCheckpointFlag(marker.transform, false);
    }

    private void ShowCheckpointFlag(Transform marker, bool reached) {
        foreach (Transform child in marker) {
            child.gameObject.SetActive(false);
            Destroy(child.gameObject);
        }

        Vector3 position = marker.position;
        string name = reached ? "flagGreen" : "flagCheckers";
        GameObject flag = Resources.Load<GameObject>("BarnCourse/Racing/" + name);
        if (!flag) return;
        var model = Instantiate(flag, marker);
        Bounds bounds = GetBounds(model);
        if (bounds.size.y <= 0.01f) return;
        model.transform.localScale *= 2.4f / bounds.size.y;
        bounds = GetBounds(model);
        model.transform.position += new Vector3(position.x + CellSize * 1.7f - bounds.center.x,
                                                position.y - bounds.min.y, position.z - bounds.center.z);
    }

    private void CheckCourseFlag(int playerIndex, Vector3 from, Vector3 to) {
        HashSet<int> playerFlags = reachedFlags[playerIndex];
        for (int i = 0; i < courseFlags.Count; i++) {
            if (playerFlags.Contains(i)) continue;
            Vector3 flag = courseFlags[i];
            float front = flag.z - 0.65f;
            if (to.z < front || from.z >= front) continue;
            float fraction = (front - from.z) / (to.z - from.z);
            Vector3 crossing = Vector3.Lerp(from, to, fraction);
            if (Mathf.Abs(crossing.x - flag.x) > CellSize * (SideColumn + 0.5f) ||
                crossing.y < flag.y - 0.2f || crossing.y > flag.y + 3.6f) continue;

            playerFlags.Add(i);
            bool first = checkpointFirstPlayers[i] < 0;
            int points = first ? 150 : 100;
            if (first) checkpointFirstPlayers[i] = playerIndex;
            scores[playerIndex] += points;
            notice = PlayerName(playerIndex) + (first ? " reached checkpoint first: +" : " checkpoint: +") + points;
            checkpointNotice = true;
            noticeUntil = Time.unscaledTime + 2.5f;
            ShowCheckpointFlag(checkpointMarkers[i], true);
            BurstAt(crossing, new Color(0.28f, 1f, 0.52f), 36, true);
            BurstAt(flag + new Vector3(CellSize * 1.7f, 1.65f, 0f), new Color(1f, 0.81f, 0.2f), 28);
            bool finished = i == courseFlags.Count - 1;
            if (finished) {
                int finishBonus = firstPlayerAtEnd < 0 ? 120 : 60;
                if (firstPlayerAtEnd < 0) firstPlayerAtEnd = playerIndex;
                scores[playerIndex] += finishBonus;
                playerFinishedRound[playerIndex] = true;
                notice = PlayerName(playerIndex) + " finished this round: +" + finishBonus;
                noticeUntil = Time.unscaledTime + 2f;
                RemoveRider(playerIndex);
            }

            if (scores[playerIndex] >= WinningScore) {
                winningPlayer = playerIndex;
                RemoveRiders();
                phase = RoundPhase.Won;
                notice = PlayerName(playerIndex) + " reached " + WinningScore + " points and wins!";
                noticeUntil = Time.unscaledTime + 3f;
                return;
            }

            if (finished) {
                ResolveRideIfComplete();
                return;
            }
        }
    }

    private void ResolveRideIfComplete() {
        if (!playerFinishedRound[0] || !playerFinishedRound[1])
            return;

        if (winningPlayer >= 0) {
            phase = RoundPhase.Won;
            return;
        }

        phase = RoundPhase.RoundSummary;
        summaryRemaining = 2.5f;
    }

    private void RespawnAtFlag(int playerIndex, Vector3 death) {
        float nearest = float.PositiveInfinity;
        Vector3 destination = spawnPoint;
        foreach (int index in reachedFlags[playerIndex]) {
            Vector3 flag = courseFlags[index];
            Vector3 point = flag + new Vector3(0f, 0.58f, -0.9f);
            float distance = (point - death).sqrMagnitude;
            if (distance >= nearest) continue;
            nearest = distance;
            destination = point;
        }
        SpawnRider(playerIndex, destination + (playerIndex == 0 ? Vector3.left : Vector3.right) * 0.72f);
        notice = PlayerName(playerIndex) + " back on the course";
        checkpointNotice = false;
        noticeUntil = Time.unscaledTime + 1.5f;
    }

    private void ResetCourse(bool showMenu) {
        RemoveRiders();
        preview.SetActive(false);
        foreach (Transform parent in new[] { pieces, flagGroup }) {
            foreach (Transform item in parent) {
                item.gameObject.SetActive(false);
                Destroy(item.gameObject);
            }
        }
        courseFlags.Clear();
        checkpointMarkers.Clear();
        checkpointFirstPlayers.Clear();
        reachedFlags[0].Clear();
        reachedFlags[1].Clear();
        sawBlades.Clear();
        tileHeights.Clear();
        trackColliders.Clear();
        obstacles.Clear();
        hazardCells.Clear();
        scores[0] = 0;
        scores[1] = 0;
        winningPlayer = -1;
        firstPlayerAtEnd = -1;
        runTime = 0f;
        round = 1;
        initialBuildPending = true;
        noticeUntil = 0f;
        sectionAddedThisRound = false;
        obstaclePlacements = 0;
        nextHeight = 0f;
        nextRow = -(SectionRows / 2);
        firstRow = nextRow;
        if (startingPlatform && startingPlatform.childCount > 0) RegisterStartingPlatform();
        else AppendSection(Piece.Grass);
        AddCourseFlag();
        if (showMenu) phase = RoundPhase.Menu;
        else BeginBuilderTurn(0);
    }

    private void BurstAt(Vector3 point, Color tint, int count, bool checkpointRing = false) {
        if (!courseParticles) {
            var effects = new GameObject("Checkpoint and Splash Effects");
            effects.transform.SetParent(transform, false);
            courseParticles = effects.AddComponent<ParticleSystem>();
            courseParticles.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
            var settings = courseParticles.main;
            settings.loop = false;
            settings.playOnAwake = false;
            settings.simulationSpace = ParticleSystemSimulationSpace.World;
            settings.startLifetime = new ParticleSystem.MinMaxCurve(0.28f, 0.65f);
            settings.gravityModifier = 0.53f;
            settings.maxParticles = 140;
            var emission = courseParticles.emission;
            emission.enabled = false;
            var color = courseParticles.colorOverLifetime;
            color.enabled = true;
            var fade = new Gradient();
            fade.SetKeys(new[] {new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1)},
                         new[] {new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1)});
            color.color = new ParticleSystem.MinMaxGradient(fade);
            courseParticleMaterial = new Material(Shader.Find("Pogo Barn/Cartoon Puff"));
            effects.GetComponent<ParticleSystemRenderer>().sharedMaterial = courseParticleMaterial;
        }
        if (!courseParticles.isPlaying) courseParticles.Play();
        for (int i = 0; i < count; i++) {
            float angle = i * Mathf.PI * 2f / count;
            Vector2 spread = checkpointRing ? new Vector2(Mathf.Cos(angle), Mathf.Sin(angle)) : Random.insideUnitCircle;
            var particle = new ParticleSystem.EmitParams {
                position = point,
                velocity = checkpointRing
                    ? new Vector3(spread.x * 4.2f, 0.9f, spread.y * 4.2f)
                    : new Vector3(spread.x * 3f, Random.Range(1f, 4.5f), spread.y * 3f),
                startColor = Color.Lerp(tint, Color.white, Random.value * 0.68f),
                startSize = checkpointRing ? .30f : Random.Range(0.10f, 0.33f),
                startLifetime = checkpointRing ? .9f : Random.Range(.28f, .65f)
            };
            courseParticles.Emit(particle, 1);
        }
    }

    private void BeginBuilderTurn(int playerIndex) {
        builderPlayerIndex = playerIndex;
        placedThisRound = false;
        obstaclePlacements = 0;
        buildTurnRemaining = buildTurnSeconds;

        sectionAddedThisRound = false;

        if (playerIndex == 0) {
            foreach (HashSet<int> flags in reachedFlags) {
                foreach (int index in flags)
                    ShowCheckpointFlag(checkpointMarkers[index], false);
                flags.Clear();
            }
        }

        OfferBuildPieces();
    }

    private void AdvanceBuilderTurn() {

        placedThisRound = false;

        if (builderPlayerIndex == 0) {
            BeginBuilderTurn(1);
            return;
        }

        if (!sectionAddedThisRound) {
            AppendSection(Piece.Grass);
            AddCourseFlag();
        }
        for (int i = 0; i < checkpointFirstPlayers.Count; i++)
            checkpointFirstPlayers[i] = -1;
        if (initialBuildPending)
            initialBuildPending = false;
        else
            round++;
        BeginRide();
    }

    private void OfferBuildPieces() {
        offers.Clear();
        DrawFrom(new List<(Piece piece, PrefabOption custom)>(BuildChoices(true)), 2);
        DrawFrom(new List<(Piece piece, PrefabOption custom)>(BuildChoices(false)), 2);
        preview.SetActive(false);
        phase = RoundPhase.Choosing;
        buildTurnRemaining = buildTurnSeconds;
    }

    private IEnumerable<(Piece piece, PrefabOption custom)> BuildChoices(bool platforms) {
        Piece[] pieces = platforms ? Blueprints : new[] {
            Piece.Saw, Piece.Spikes, Piece.Wall, Piece.Barrier,
            Piece.Barrel, Piece.Crate, Piece.Posts
        };

        foreach (Piece piece in pieces)
            yield return (piece, null);

        foreach (PrefabOption option in customPrefabs) {
            if (option == null || option.prefab == null) continue;
            if (IsPlatformPrefab(option.prefab) == platforms)
                yield return (platforms ? Piece.Grass : Piece.Barrel, option);
        }
    }

    private void DrawFrom(List<(Piece piece, PrefabOption custom)> pool, int count) {
        for (int i = 0; i < count && pool.Count > 0; i++) {
            int index = Random.Range(0, pool.Count);
            offers.Add(pool[index]);
            pool.RemoveAt(index);
        }
    }

    private static bool HasSectionTile(Piece piece, int column, int row) {
        if (row == 0 || row == SectionRows - 1) return true;
        if (piece == Piece.Gap) return row != SectionRows / 2;
        if (piece == Piece.Bridge) return Mathf.Abs(column) <= 1 || (row != 2 && column == 2);
        if (piece == Piece.Runway) return Mathf.Abs(column) <= 1;
        if (piece == Piece.Chicane) return row < 3 ? column >= -1 : column <= 1;
        return true;
    }

    private static bool IsRampRow(Piece piece, int row)
        => (piece == Piece.Ramp && row == 2) || (piece == Piece.Terrace && (row == 1 || row == 3));

    private static float SectionElevation(Piece piece, int row) {
        if (piece == Piece.Ramp) return row > 2 ? RampRise : 0f;
        if (piece == Piece.Terrace) return (row > 1 ? RampRise : 0f) + (row > 3 ? RampRise : 0f);
        return 0f;
    }
}
