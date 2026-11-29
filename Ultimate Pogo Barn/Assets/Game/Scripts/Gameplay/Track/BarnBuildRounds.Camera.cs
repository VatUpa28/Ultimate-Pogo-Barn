using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds {
    private void CreateCameraAndLight() {
        var cameraObject = new GameObject("Map Camera");
        cameraObject.transform.SetParent(transform);
        mapCamera = cameraObject.AddComponent<Camera>();
        mapCamera.fieldOfView = 47f;
        mapCamera.clearFlags = CameraClearFlags.SolidColor;
        mapCamera.backgroundColor = new Color(0.65f, 0.86f, 0.98f);
        mapCamera.GetUniversalAdditionalCameraData().antialiasing = AntialiasingMode.SubpixelMorphologicalAntiAliasing;
        mapCamera.transform.SetPositionAndRotation(CameraOffset, Quaternion.LookRotation(-CameraOffset));

        var lightObject = new GameObject("Sun");
        lightObject.transform.SetParent(transform);
        lightObject.transform.rotation = Quaternion.Euler(48f, -26f, 0f);
        lightObject.AddComponent<Light>().type = LightType.Directional;
    }

    private void MoveCamera() {
        Keyboard keyboard = Keyboard.current;
        Mouse mouse = Mouse.current;
        float deltaTime = Time.unscaledDeltaTime;
        if (mouse != null) {
            if (mouse.rightButton.isPressed) {
                Vector2 turn = mouse.delta.ReadValue();
                buildYaw += turn.x * .26f;
                buildPitch = Mathf.Clamp(buildPitch - turn.y * .20f, 16f, 78f);
            }
            buildZoom = Mathf.Clamp(buildZoom - mouse.scroll.ReadValue().y * .0013f, .45f, 2.2f);
        }
        Quaternion orbit = Quaternion.Euler(buildPitch, buildYaw, 0f);
        if (keyboard != null) {
            Vector3 input = new Vector3((keyboard.dKey.isPressed ? 1 : 0) - (keyboard.aKey.isPressed ? 1 : 0),
                                        (keyboard.eKey.isPressed ? 1 : 0) - (keyboard.qKey.isPressed ? 1 : 0),
                                        (keyboard.wKey.isPressed ? 1 : 0) - (keyboard.sKey.isPressed ? 1 : 0));
            viewCenter += Quaternion.Euler(0, buildYaw, 0) * input.normalized * (15f * deltaTime * buildZoom);
        }
        float center = courseColumn * CellSize;
        viewCenter.x = Mathf.Clamp(viewCenter.x, center - 42f, center + 42f);
        viewCenter.y = Mathf.Clamp(viewCenter.y, nextHeight - 12f, nextHeight + 32f);
        viewCenter.z = Mathf.Clamp(viewCenter.z, firstRow * CellSize - 25f, (nextRow + SectionRows) * CellSize + 30f);
        Vector3 desired = viewCenter + orbit * (Vector3.back * 21f * buildZoom);
        desired.y = Mathf.Max(desired.y, backdrop != null ? backdrop.SurfaceHeight + 1f : -2f);
        float blend = 1f - Mathf.Exp(-15f * deltaTime);
        mapCamera.transform.SetPositionAndRotation(Vector3.Lerp(mapCamera.transform.position, desired, blend),
                                                   Quaternion.Slerp(mapCamera.transform.rotation, orbit, blend));
    }

    private void EnsurePlayer2Camera() {
        if (player2Camera != null || mapCamera == null)
            return;
        GameObject cameraObject = new GameObject("Player 2 Camera");
        cameraObject.transform.SetParent(transform);
        player2Camera = cameraObject.AddComponent<Camera>();
        player2Camera.CopyFrom(mapCamera);
        player2Camera.enabled = true;
        player2Camera.targetTexture = null;
        player2Camera.rect = new Rect(0.5f, 0f, 0.5f, 1f);
        player2Camera.GetUniversalAdditionalCameraData().renderType = CameraRenderType.Base;
    }

    private void FollowRider(int playerIndex, bool immediate, Camera cameraOverride = null) {
        GameObject riderToFollow = playerIndex == 0 ? rider : riderPlayer2;
        Camera followCamera = playerIndex == 0 ? mapCamera : player2Camera;
        if (cameraOverride != null) followCamera = cameraOverride;
        if (riderToFollow == null || followCamera == null)
            return;

        Vector3 target = riderToFollow.transform.position + Vector3.up * 1.15f;
        float blend = immediate ? 1f : 1f - Mathf.Exp(-10f * Time.unscaledDeltaTime);
        Vector3 offset = new Vector3(0f, 2.05f, -6.3f);
        Vector3 desired = Vector3.Lerp(followCamera.transform.position, target + offset, blend);
        desired.x = target.x;
        Vector3 cameraRay = desired - target;
        if (Physics.SphereCast(target, 0.22f, cameraRay.normalized, out RaycastHit hit, cameraRay.magnitude,
                               ~0, QueryTriggerInteraction.Ignore))
            desired = target + cameraRay.normalized * Mathf.Max(0.45f, hit.distance - 0.2f);

        desired.y = Mathf.Max(desired.y, target.y + 0.35f);
        followCamera.transform.SetPositionAndRotation(desired, Quaternion.LookRotation(new Vector3(0f, -0.24f, 1f), Vector3.up));
    }
}
