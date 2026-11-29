using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds {
    private GUIStyle CourseButton() {
        var style = new GUIStyle(GUI.skin.button) { fontSize = 16 };
        if (menuButton) {
            style.normal.background = menuButton;
            style.active.background = menuHover ? menuHover : menuButton;
            style.hover.background = style.active.background;
            style.border = new RectOffset(8, 8, 8, 8);
        }
        return style;
    }

    private void DrawCourseUI() {
        var button = CourseButton();
        if (phase == RoundPhase.SelectingCharacter) {
            if (activeCharacterSelection == null) {
                phase = RoundPhase.Menu;
                return;
            }

            if (activeCharacterSelection.Draw(button, menuHeading)) {
                activeCharacterSelection = null;
                phase = RoundPhase.Menu;
            }

            return;
        }

        if (phase == RoundPhase.Countdown) {
            DrawPlayerStatus();
            Rect countdownPanel = new Rect(Screen.width * .35f, Screen.height * .38f, Screen.width * .30f, 120f);
            GUI.Box(countdownPanel, GUIContent.none);
            var countdownStyle = new GUIStyle(menuHeading) { fontSize = 64, alignment = TextAnchor.MiddleCenter };
            GUI.Label(countdownPanel, Mathf.CeilToInt(countdownRemaining).ToString(), countdownStyle);
            return;
        }

        if (phase == RoundPhase.RoundSummary) {
            DrawRoundSummary();
            return;
        }

        if (phase == RoundPhase.Choosing) {
            DrawBlueprints(button);
            return;
        }

        if (phase == RoundPhase.Placing) {
            DrawPlayerStatus();
            Rect banner = new Rect(Screen.width * .25f, Screen.height - 78f, Screen.width * .5f, 58f);
            GUI.Box(banner, PlayerName(builderPlayerIndex) + " places one piece  |  " + Mathf.CeilToInt(buildTurnRemaining) + "s remaining");
            return;
        }

        string timer = string.Format("{0:00}:{1:00}", (int)runTime / 60, (int)runTime % 60);
        if (phase == RoundPhase.Menu || phase == RoundPhase.Won) {
            float width = Mathf.Min(480, Screen.width - 24);
            float height = phase == RoundPhase.Won ? 350f : 440f;
            var panel = new Rect((Screen.width - width) / 2f, (Screen.height - height) * 0.5f, width, height);
            GUI.Box(panel, GUIContent.none);
            if (phase == RoundPhase.Won) {
                DrawScoreBar(panel, 0, Player1Name, scores[0], new Color(.30f, .73f, 1f));
                DrawScoreBar(panel, 1, Player2Name, scores[1], new Color(1f, .63f, .28f));
            }
            GUILayout.BeginArea(new Rect(panel.x + 22, panel.y + 18, panel.width - 44, panel.height - 36));
            var heading = new GUIStyle(menuHeading) {fontSize = 30, alignment = TextAnchor.MiddleCenter};
            GUILayout.Label(phase == RoundPhase.Menu ? "Ultimate Pogo Barn" : PlayerName(winningPlayer) + " wins!", heading);
            GUILayout.Space(10);
            if (phase == RoundPhase.Menu) {
                GUILayout.Label("Player Names");

                GUILayout.BeginHorizontal();
                GUILayout.Label("Player 1:", GUILayout.Width(75));
                player1NameInput = GUILayout.TextField(player1NameInput, 15);
                GUILayout.EndHorizontal();

                GUILayout.BeginHorizontal();
                GUILayout.Label("Player 2:", GUILayout.Width(75));
                player2NameInput = GUILayout.TextField(player2NameInput, 15);
                GUILayout.EndHorizontal();

                if (GUILayout.Button("Apply Names", GUILayout.Height(30))) {
                    Player1Name = player1NameInput;
                    Player2Name = player2NameInput;

                    player1NameInput = Player1Name;
                    player2NameInput = Player2Name;
                }

                GUILayout.Space(8);

                if (GUILayout.Button("Play", button, GUILayout.Height(47)))
                    ResetCourse(false);

                for (int player = 0; player < 2; player++) {
                    if (!GUILayout.Button("Customize Player " + (player + 1), button, GUILayout.Height(40))) continue;
                    activeCharacterSelection = player == 0 ? characterSelection : characterSelectionPlayer2;
                    if (activeCharacterSelection == null) continue;
                    activeCharacterSelection.Open();
                    phase = RoundPhase.SelectingCharacter;
                }
            }
            else {
                GUILayout.Space(124);
                GUILayout.Label("P1 " + scores[0] + "   |   P2 " + scores[1] + " points   |   " + timer);
                if (GUILayout.Button("Restart", button, GUILayout.Height(43))) ResetCourse(false);
                if (GUILayout.Button("Main Menu", button, GUILayout.Height(43))) ResetCourse(true);
            }
            GUILayout.EndArea();
            return;
        }

        GUI.Box(new Rect((Screen.width - 310) * .5f, 12, 310, 46),
                "TIME " + timer + "   P1 " + scores[0] + "   P2 " + scores[1], menuHeading);
        if (phase == RoundPhase.Riding)
            DrawPlayerStatus();
        if (Time.unscaledTime < noticeUntil) {
            Rect banner = new Rect((Screen.width - 300) * .5f, 62, 300, 38);
            Color original = GUI.color;
            GUI.color = checkpointNotice ? new Color(0.07f, 0.48f, 0.27f, 0.95f) : new Color(0.10f, 0.20f, 0.32f, 0.95f);
            GUI.DrawTexture(banner, Texture2D.whiteTexture);
            GUI.color = original;
            var centered = new GUIStyle(menuHeading) { alignment = TextAnchor.MiddleCenter };
            GUI.Label(banner, notice, centered);
        }

    }

    private void DrawPlayerStatus() {
        DrawPlayerStatusPanel(0, new Rect(14f, Screen.height - 92f, 250f, 76f));
        DrawPlayerStatusPanel(1, new Rect(Screen.width - 264f, Screen.height - 92f, 250f, 76f));
    }

    private void DrawPlayerStatusPanel(int playerIndex, Rect panel) {
        GUI.Box(panel, GUIContent.none);
        string name = "P" + (playerIndex + 1);
        GUI.Label(new Rect(panel.x + 10f, panel.y + 6f, panel.width - 20f, 22f),
            name + "  |  respawns " + respawnsRemaining[playerIndex] + "  |  " + scores[playerIndex] + " pts");
        GameObject target = playerIndex == 0 ? rider : riderPlayer2;
        PlayerController controller = target != null ? target.GetComponent<PlayerController>() : null;
        Rect bar = new Rect(panel.x + 10f, panel.y + 40f, panel.width - 20f, 20f);
        GUI.color = new Color(.08f, .12f, .17f, .9f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        if (controller != null && controller.IsCharging) {
            bar.width *= controller.JumpCharge;
            GUI.color = Color.Lerp(new Color(.36f, .78f, 1f), new Color(.42f, 1f, .52f), controller.JumpCharge);
            GUI.DrawTexture(bar, Texture2D.whiteTexture);
        }
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.x + 10f, panel.y + 39f, panel.width - 20f, 20f), "Jump charge");
    }

    private void DrawRoundSummary() {
        float width = Mathf.Min(560f, Screen.width - 32f);
        float height = 250f;
        Rect panel = new Rect((Screen.width - width) * .5f, (Screen.height - height) * .5f, width, height);
        GUI.Box(panel, GUIContent.none);
        var heading = new GUIStyle(menuHeading) { fontSize = 26, alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(panel.x + 18f, panel.y + 14f, width - 36f, 38f), "Round " + round + " scores", heading);
        DrawScoreBar(panel, 0, Player1Name, scores[0], new Color(.30f, .73f, 1f));
        DrawScoreBar(panel, 1, Player2Name, scores[1], new Color(1f, .63f, .28f));
        var note = new GUIStyle(menuHeading) { alignment = TextAnchor.MiddleCenter };
        GUI.Label(new Rect(panel.x + 20f, panel.yMax - 42f, width - 40f, 28f), "Next obstacle turns begin shortly", note);
    }

    private void DrawScoreBar(Rect panel, int index, string label, int score, Color color) {
        float y = panel.y + 82f + index * 64f;
        GUI.Label(new Rect(panel.x + 26f, y, 90f, 28f), label);
        Rect bar = new Rect(panel.x + 118f, y + 3f, panel.width - 178f, 22f);
        GUI.color = new Color(.08f, .12f, .17f, .95f);
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        bar.width *= Mathf.Clamp01(score / (float)WinningScore);
        GUI.color = color;
        GUI.DrawTexture(bar, Texture2D.whiteTexture);
        GUI.color = Color.white;
        GUI.Label(new Rect(panel.xMax - 56f, y, 48f, 28f), score.ToString());
    }

    private void DrawBlueprints(GUIStyle button) {
        Color previousBackground = GUI.color;
        GUI.color = new Color(.07f, .11f, .16f, 1f);
        GUI.DrawTexture(new Rect(0f, 0f, Screen.width, Screen.height), Texture2D.whiteTexture);
        GUI.color = previousBackground;

        float width = Mathf.Min(Screen.width - 30f, 980f);
        float cardWidth = (width - 46f) / 4f;
        float cardHeight = Mathf.Min(262f, Screen.height * .48f);
        float left = (Screen.width - width) * .5f;
        float top = (Screen.height - cardHeight) * .48f;
        GUI.Box(new Rect(left, top - 54, width, cardHeight + 68), GUIContent.none);
        string title = PlayerName(builderPlayerIndex) + " - choose one piece   " + Mathf.CeilToInt(buildTurnRemaining) + "s";
        GUI.Label(new Rect(left + 17, top - 41, width - 30, 34), title, menuHeading);

        var categoryStyle = new GUIStyle(GUI.skin.label) { alignment = TextAnchor.MiddleLeft };
        categoryStyle.normal.textColor = new Color(.65f,.78f,.9f);
        for (int i = 0; i < offers.Count; i++) {
            var offer = offers[i];
            bool platform = IsPlatform(offer.piece, offer.custom);
            string label = offer.custom != null
                ? (string.IsNullOrWhiteSpace(offer.custom.displayName) ? offer.custom.prefab.name : offer.custom.displayName)
                : (offer.piece == Piece.Grass ? "Platform" : offer.piece.ToString());
            Rect card = new Rect(left + 14 + i * (cardWidth + 6), top, cardWidth, cardHeight);
            Color previous = GUI.color;
            GUI.color = PiecePhotoBackground;
            GUI.DrawTexture(card, Texture2D.whiteTexture);
            GUI.color = previous;
            GUI.Label(new Rect(card.x + 10, card.y + 5, card.width - 20, 22), platform ? "Platform - 1 placement" : "Obstacle - up to 3", categoryStyle);
            Texture photo = GetPiecePhoto(offer.piece, offer.custom);
            if (photo != null)
                GUI.DrawTexture(new Rect(card.x + 5, card.y + 26, card.width - 10, card.height - 73), photo, ScaleMode.ScaleToFit, false);

            bool clickedPhoto = GUI.Button(new Rect(card.x, card.y, card.width, card.height - 43f), GUIContent.none, GUIStyle.none);
            bool clickedName = GUI.Button(new Rect(card.x + 5, card.yMax - 43f, card.width - 10, 37), label, button);
            if (!clickedPhoto && !clickedName) continue;
            if (offer.custom != null) ChoosePrefab(offer.custom);
            else Choose(offer.piece);
            phase = RoundPhase.Placing;
        }

    }
}
