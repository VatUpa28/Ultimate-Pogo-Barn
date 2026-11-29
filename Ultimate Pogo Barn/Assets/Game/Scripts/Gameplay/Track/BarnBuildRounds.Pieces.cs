using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.Rendering.Universal;

public partial class BarnBuildRounds {
    private void AppendSection(Piece piece) {
        GameObject section = CreateSection(piece, modelMaterial, true);
        section.transform.SetParent(pieces);
        section.transform.position = CellPosition(new Vector2Int(courseColumn, nextRow), nextHeight);
        nextRow += SectionRows;
        nextHeight += SectionElevation(piece, SectionRows - 1);
    }

    private GameObject CreateSection(Piece piece, Material material, bool solid) {
        var section = new GameObject(piece + " Section");
        for (int row = 0; row < SectionRows; row++) {
            Piece tilePiece = IsRampRow(piece, row) ? Piece.Ramp : Piece.Grass;
            float height = SectionElevation(piece, row);
            for (int column = -SideColumn; column <= SideColumn; column++) {
                if (!HasSectionTile(piece, column, row)) continue;
                GameObject tile = CreateTile(tilePiece, material, solid);
                tile.transform.SetParent(section.transform, false);
                tile.transform.localPosition = new Vector3(column * CellSize, height, row * CellSize);
                if (solid) {
                    tileHeights.Add(new Vector2Int(courseColumn + column, nextRow + row), nextHeight + height);
                    RegisterTrackTile(tile);
                }
            }
        }

        return section;
    }

    private void RegisterTrackTile(GameObject tile) {
        if (!tile.TryGetComponent<PogoSurface>(out _))
            tile.AddComponent<PogoSurface>();
        foreach (Collider collider in tile.GetComponentsInChildren<Collider>())
            trackColliders.Add(collider);
    }

    private GameObject CreateTile(Piece piece, Material material, bool solid) {
        var root = new GameObject(piece + " Tile");
        bool isRamp = piece == Piece.Ramp;
        GameObject model = Instantiate(models[(int)piece], root.transform);
        if (isRamp) {
            model.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            model.transform.localScale *= CellSize / 2f;
        }
        else
            model.transform.localScale *= CellSize;

        ApplyMaterial(model, material);
        Bounds bounds = GetBounds(model);
        float surface = isRamp ? bounds.min.y + RampLowEdge : bounds.max.y;
        model.transform.localPosition -= new Vector3(bounds.center.x, surface, bounds.center.z);

        if (solid && isRamp) {
            foreach (MeshFilter filter in model.GetComponentsInChildren<MeshFilter>())
                filter.gameObject.AddComponent<MeshCollider>().sharedMesh = filter.sharedMesh;
        }
        else if (solid) {
            BoxCollider collider = root.AddComponent<BoxCollider>();
            collider.size = new Vector3(CellSize, bounds.size.y, CellSize);
            collider.center = Vector3.down * bounds.extents.y;
        }

        return root;
    }

    private GameObject CreateObstacle(Piece piece, Material material, bool forPhoto = false) {
        if (piece == Piece.Saw) return CreateSaw(material, forPhoto);
        var root = new GameObject(piece.ToString());
        GameObject asset = piece == Piece.Barrier ? Resources.Load<GameObject>("BarnCourse/Racing/barrierRed") : models[(int)piece];
        GameObject model = Instantiate(asset, root.transform);
        if (material != modelMaterial || piece != Piece.Barrier)
            ApplyMaterial(model, material == modelMaterial && piece == Piece.Spikes ? DungeonMaterial() : material);
        Bounds bounds = GetBounds(model);
        if (piece == Piece.Wall) {
            model.transform.localScale = Vector3.Scale(model.transform.localScale,
                new Vector3(1.8f / bounds.size.x, 1.45f / bounds.size.y, 0.38f / bounds.size.z));
        }
        else {
            model.transform.localScale *= 1.35f / Mathf.Max(bounds.size.x, bounds.size.z);
        }
        bounds = GetBounds(model);
        model.transform.localPosition -= new Vector3(bounds.center.x, bounds.min.y, bounds.center.z);
        return root;
    }

    private void PlacePrefab(GameObject prefab) {
        var anchor = new GameObject(prefab.name);
        anchor.SetActive(false);
        Instantiate(prefab, anchor.transform);
        Bounds bounds = AlignModelBottom(anchor);
        if (anchor.GetComponentInChildren<Collider>(true) == null && bounds.size.sqrMagnitude > 0f) {
            BoxCollider collider = anchor.AddComponent<BoxCollider>();
            collider.center = bounds.center;
            collider.size = bounds.size;
        }

        if (!anchor.GetComponent<PogoSurface>())
            anchor.AddComponent<PogoSurface>();
        anchor.transform.SetParent(pieces, false);
        anchor.transform.SetPositionAndRotation(hoverPosition, hoverRotation);
        anchor.SetActive(true);
    }

    private void CopyModelForPreview(Transform source, Transform parent, bool keepMaterials = false) {
        if (!source.gameObject.activeSelf)
            return;

        var copy = new GameObject(source.name);
        copy.transform.SetParent(parent, false);
        copy.transform.SetLocalPositionAndRotation(source.localPosition, source.localRotation);
        copy.transform.localScale = source.localScale;

        Mesh mesh = null;
        if (source.TryGetComponent(out MeshRenderer renderer) && renderer.enabled &&
            source.TryGetComponent(out MeshFilter filter))
            mesh = filter.sharedMesh;
        else if (source.TryGetComponent(out SkinnedMeshRenderer skinned) && skinned.enabled)
            mesh = skinned.sharedMesh;

        if (mesh != null) {
            copy.AddComponent<MeshFilter>().sharedMesh = mesh;
            var materials = new Material[mesh.subMeshCount];
            Material[] originals = source.GetComponent<Renderer>().sharedMaterials;
            for (int i = 0; i < materials.Length; i++)
                materials[i] = keepMaterials && i < originals.Length ? originals[i] : previewMaterial;
            copy.AddComponent<MeshRenderer>().sharedMaterials = materials;
        }

        foreach (Transform child in source)
            CopyModelForPreview(child, copy.transform, keepMaterials);
    }

    private static Bounds AlignModelBottom(GameObject anchor) {
        Bounds bounds = GetBounds(anchor, true);
        if (bounds.size == Vector3.zero) return bounds;

        Vector3 offset = new Vector3(-bounds.center.x, -bounds.min.y, -bounds.center.z);
        foreach (Transform child in anchor.transform)
            child.localPosition += offset;
        bounds.center += offset;
        return bounds;
    }

    private static void ApplyMaterial(GameObject model, Material material) {
        foreach (Renderer renderer in model.GetComponentsInChildren<Renderer>())
            renderer.sharedMaterial = material;
    }

    private static Vector3 CellPosition(Vector2Int cell, float height) {
        return new Vector3(cell.x * CellSize, height, cell.y * CellSize);
    }

    private static Bounds GetBounds(GameObject model, bool includeInactive = false) {
        Renderer[] renderers = model.GetComponentsInChildren<Renderer>(includeInactive);
        if (renderers.Length == 0) return new Bounds();

        Bounds bounds = renderers[0].bounds;
        for (int i = 1; i < renderers.Length; i++)
            bounds.Encapsulate(renderers[i].bounds);
        return bounds;
    }
}
