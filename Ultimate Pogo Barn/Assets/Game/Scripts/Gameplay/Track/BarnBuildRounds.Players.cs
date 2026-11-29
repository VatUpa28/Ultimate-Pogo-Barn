using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds {
    private void BeginRide() {
        phase = RoundPhase.Countdown;
        preview.SetActive(false);
        respawnsRemaining[0] = 1;
        respawnsRemaining[1] = 1;
        playerFinishedRound[0] = false;
        playerFinishedRound[1] = false;
        firstPlayerAtEnd = -1;
        countdownRemaining = 3f;
        var spawnCell = new Vector2Int(courseColumn, firstRow);
        bool foundClearCell = false;
        float bestScore = float.PositiveInfinity;
        foreach (Vector2Int cell in tileHeights.Keys) {
            if (obstacles.Contains(cell))
                continue;
            float score = (cell.y - firstRow) * 3f + Mathf.Abs(cell.x - courseColumn);
            if (score >= bestScore)
                continue;
            bestScore = score;
            spawnCell = cell;
            foundClearCell = true;
        }

        if (!foundClearCell && !tileHeights.ContainsKey(spawnCell)) {
            foreach (Vector2Int cell in tileHeights.Keys) {
                spawnCell = cell;
                break;
            }
        }

        spawnPoint = CellPosition(spawnCell, tileHeights[spawnCell] + (foundClearCell ? 0.58f : 3f));
        EnsurePlayer2Camera();
        SpawnRider(0, spawnPoint + Vector3.left * 0.72f);
        SpawnRider(1, spawnPoint + Vector3.right * 0.72f);
        foreach (InputAction action in playerMoveActions) action.Disable();
        foreach (InputAction action in playerJumpActions) action.Disable();
        FollowRider(0, true);
        FollowRider(1, true);
    }

    private static InputAction CreateMoveAction(int playerIndex) {
        InputAction action = new InputAction("Move P" + (playerIndex + 1), InputActionType.Value, expectedControlType: "Vector2");
        bool playerOne = playerIndex == 0;
        action.AddCompositeBinding("2DVector")
            .With("Up", playerOne ? "<Keyboard>/w" : "<Keyboard>/upArrow")
            .With("Down", playerOne ? "<Keyboard>/s" : "<Keyboard>/downArrow")
            .With("Left", playerOne ? "<Keyboard>/a" : "<Keyboard>/leftArrow")
            .With("Right", playerOne ? "<Keyboard>/d" : "<Keyboard>/rightArrow");
        return action;
    }

    private void SpawnRider(int playerIndex, Vector3 position) {
        GameObject oldRider = playerIndex == 0 ? rider : riderPlayer2;
        if (oldRider != null) {
            oldRider.SetActive(false);
            Destroy(oldRider);
        }

        nextHazardTime[playerIndex] = 0f;
        GameObject newRider = Instantiate(pogoPlayerPrefab, position, Quaternion.identity, transform);
        newRider.name = playerIndex == 0 ? Player1Name : Player2Name;
        (playerIndex == 0 ? characterSelection : characterSelectionPlayer2)?.ApplyToRider(newRider, playerIndex);
        PlayerController controller = newRider.GetComponent<PlayerController>();
        if (controller != null)
            controller.SetLocalInputActions(playerMoveActions[playerIndex], playerJumpActions[playerIndex]);

        if (playerIndex == 0) {
            rider = newRider;
            riderInWater = false;
            previousRiderPosition = position;
        }
        else {
            riderPlayer2 = newRider;
            player2InWater = false;
            previousPlayer2Position = position;
        }
    }

    private void RemoveRider(int playerIndex) {
        GameObject target = playerIndex == 0 ? rider : riderPlayer2;
        if (target == null)
            return;
        target.SetActive(false);
        Destroy(target);
        if (playerIndex == 0) rider = null;
        else riderPlayer2 = null;
    }

    private void RemoveRiders() {
        RemoveRider(0);
        RemoveRider(1);
    }

    private void UpdateRider(int playerIndex) {
        GameObject target = playerIndex == 0 ? rider : riderPlayer2;
        if (target == null) return;
        Vector3 position = target.transform.position;
        bool inWater = playerIndex == 0 ? riderInWater : player2InWater;
        if (!inWater && position.y - 0.5f <= backdrop.SurfaceHeight) {
            backdrop.Splash(position);
            BurstAt(new Vector3(position.x, backdrop.SurfaceHeight, position.z), new Color(0.25f, 0.85f, 1f), 28);
            if (playerIndex == 0) riderInWater = true;
            else player2InWater = true;
        }
        if (position.y < backdrop.SurfaceHeight - 2.1f) {
            LoseLife(playerIndex, position);
            return;
        }
        if (HitsHazard(position) && Time.time >= nextHazardTime[playerIndex]) {
            nextHazardTime[playerIndex] = Time.time + 0.5f;
            if (hazardEffect != null)
                hazardEffect.Apply(target, () => LoseLife(playerIndex, position));
            else
                LoseLife(playerIndex, position);
            return;
        }
        Vector3 previous = playerIndex == 0 ? previousRiderPosition : previousPlayer2Position;
        CheckCourseFlag(playerIndex, previous, position);
        if (playerIndex == 0) previousRiderPosition = position;
        else previousPlayer2Position = position;
    }

    private void LoseLife(int playerIndex, Vector3 position) {
        if (respawnsRemaining[playerIndex] > 0) {
            respawnsRemaining[playerIndex]--;
            RespawnAtFlag(playerIndex, position);
        }
        else {
            playerFinishedRound[playerIndex] = true;
            RemoveRider(playerIndex);
            notice = (playerIndex == 0 ? Player1Name : Player2Name) + " is out of respawns";
            checkpointNotice = false;
            noticeUntil = Time.unscaledTime + 2f;
            ResolveRideIfComplete();
        }
    }

    private void EndRide() {
        RemoveRiders();
        FocusFront();
        buildYaw = buildCameraRotation.eulerAngles.y;
        buildPitch = 32f;
        buildZoom = 1f;
        BeginBuilderTurn(0);
    }
}
