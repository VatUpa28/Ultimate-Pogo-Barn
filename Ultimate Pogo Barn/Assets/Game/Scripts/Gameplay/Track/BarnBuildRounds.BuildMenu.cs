using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds {
    private void OnGUI() {
        if (mapCamera == null)
            return;

        GUISkin originalSkin = GUI.skin;
        if (menuSkin == null && menuFont != null) {
            menuSkin = Instantiate(originalSkin);
            menuSkin.font = menuFont;
            menuSkin.label.font = menuFont;
            menuSkin.label.fontSize = 13;
            menuSkin.label.wordWrap = true;
            menuSkin.button.font = menuFont;
            menuSkin.button.fontSize = 13;
        }

        if (menuSkin != null)
            GUI.skin = menuSkin;
        if (menuHeading == null)
            menuHeading = new GUIStyle(GUI.skin.label) { fontSize = 17 };

        try {
            DrawMenu();
        }
        finally {
            GUI.skin = originalSkin;
        }
    }

    private void DrawMenu() {

        if (pogoPlayerPrefab != null) {
            DrawCourseUI();
            return;
        }

        GUILayout.BeginArea(new Rect(0f, 0f, MenuWidth, Screen.height), GUI.skin.box);
        menuScroll = GUILayout.BeginScrollView(menuScroll);
        GUILayout.Label("Build Round " + round, menuHeading);
        GUI.enabled = !PlacementComplete;
        foreach (Piece piece in new[] { Piece.Grass, Piece.Ramp, Piece.Spikes, Piece.Barrel,
                                       round % 2 == 1 ? Piece.Crate : Piece.Posts, Piece.Wall })
            DrawChoice(piece);
        foreach (PrefabOption option in customPrefabs) {
            if (option != null && option.prefab != null)
                DrawPrefabChoice(option);
        }
        GUI.enabled = true;

        GUILayout.Space(6f);
        if (PlacementComplete) {
            if (GUILayout.Button("End Round", GUILayout.Height(28f))) {
                round++;
                sectionAddedThisRound = false;
                obstaclePlacements = 0;
                Choose(Piece.Grass);
            }
        }
        else {
            GUILayout.Label(IsPlatformSelected
                ? "Click the green preview to place the whole section at the front."
                : "Place an obstacle on an empty square.");
        }

        if (GUILayout.Button("Go to Front"))
            FocusFront();
        if (GUILayout.Button("Return to Start"))
            viewCenter = Vector3.zero;
        GUILayout.Label("Arrow keys move the camera.");
        GUILayout.EndScrollView();
        GUILayout.EndArea();
    }

    private void DrawChoice(Piece piece) {
        float width = (MenuWidth - 34f) / 3f;
        GUILayout.BeginVertical(GUILayout.Width(width));
        if (GUILayout.Button(icons[(int)piece], GUILayout.Height(54f), GUILayout.Width(width)))
            Choose(piece);
        string label = piece == Piece.Grass ? "Platform" : piece.ToString();
        GUILayout.Label(selectedPrefab == null && piece == selectedPiece ? "> " + label : label);
        GUILayout.EndVertical();
    }

    private void DrawPrefabChoice(PrefabOption option) {
        string label = string.IsNullOrWhiteSpace(option.displayName) ? option.prefab.name : option.displayName;
        if (selectedPrefab == option)
            label = "> " + label;

        var content = new GUIContent(label, option.thumbnail);
        if (!GUILayout.Button(content, GUILayout.Height(option.thumbnail == null ? 28f : 52f)))
            return;

        ChoosePrefab(option);
    }
}
