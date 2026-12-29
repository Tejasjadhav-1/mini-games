using System.Collections.Generic;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Carrom.Editor
{
    /// <summary>
    /// Instantiates the actual FBX prefab assets (carrom_board.fbx, carrom_piece.fbx, carrom_striker.fbx)
    /// into Carrom.unity with clean uniform scales, (0,0,0) rotations, and preserved prefab links,
    /// while keeping all existing physics colliders, PhysicsMaterials, PocketTriggers, and NGO components.
    /// </summary>
    public static class CarromModelSwap
    {
        private const string BoardFbxPath = "Assets/Models/carrom_board.fbx";
        private const string PieceFbxPath = "Assets/Models/carrom_piece.fbx";
        private const string StrikerFbxPath = "Assets/Models/carrom_striker.fbx";
        private const string ScenePath = "Assets/Scenes/Carrom.unity";

        [MenuItem("Carrom/Apply Imported Board & Piece Models")]
        public static void ApplyAll()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before swapping models.");
                return;
            }

            var boardFbx = AssetDatabase.LoadAssetAtPath<GameObject>(BoardFbxPath);
            var pieceFbx = AssetDatabase.LoadAssetAtPath<GameObject>(PieceFbxPath);
            var strikerFbx = AssetDatabase.LoadAssetAtPath<GameObject>(StrikerFbxPath);
            if (boardFbx == null || pieceFbx == null || strikerFbx == null)
            {
                Debug.LogError("[CarromModelSwap] Missing one or more FBX files in Assets/Models/ (carrom_board.fbx, carrom_piece.fbx, carrom_striker.fbx).");
                return;
            }

            var matWhite = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinWhite.mat");
            var matBlack = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinBlack.mat");
            var matQueen = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_QueenRed.mat");

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var boardRoot = GameObject.Find("CarromBoard");
            if (boardRoot == null)
            {
                Debug.LogError("[CarromModelSwap] CarromBoard not found in scene.");
                return;
            }

            // Remove previous visual wrapper if present
            var prevBoardVis = boardRoot.transform.Find("BoardVisual_FBX");
            if (prevBoardVis != null) Object.DestroyImmediate(prevBoardVis.gameObject);
            var prevBoardInst = boardRoot.transform.Find("carrom_board");
            if (prevBoardInst != null) Object.DestroyImmediate(prevBoardInst.gameObject);

            // Hide primitive board, rails, and flat pocket discs (keep colliders & triggers active)
            string[] hidePrimitives = { "BoardSurface", "RailNorth", "RailSouth", "RailEast", "RailWest", "Pocket_0", "Pocket_1", "Pocket_2", "Pocket_3" };
            foreach (var n in hidePrimitives)
            {
                var tr = boardRoot.transform.Find(n);
                if (tr == null) continue;
                var mr = tr.GetComponent<MeshRenderer>();
                if (mr != null)
                {
                    mr.enabled = false;
                    EditorUtility.SetDirty(mr);
                }
            }

            // Measure carrom_board.fbx playing area (submesh 1)
            var bMf = boardFbx.GetComponentInChildren<MeshFilter>();
            var bMesh = bMf.sharedMesh;
            var bVerts = bMesh.vertices;
            var sub1Idx = bMesh.GetTriangles(1);

            float maxAbsXZ = 0f;
            var yValues = new List<float>(sub1Idx.Length);
            foreach (int idx in sub1Idx)
            {
                Vector3 v = bVerts[idx];
                maxAbsXZ = Mathf.Max(maxAbsXZ, Mathf.Abs(v.x), Mathf.Abs(v.z));
                yValues.Add(v.y);
            }
            yValues.Sort();
            float playTopY = yValues[Mathf.Clamp((int)(yValues.Count * 0.85f), 0, yValues.Count - 1)];
            float holeFloorY = yValues[0];
            float boardScale = 4.0f / maxAbsXZ; // inner play area 8.0 x 8.0

            Vector3 neAvg = Vector3.zero;
            int neCount = 0;
            foreach (int idx in sub1Idx)
            {
                Vector3 v = bVerts[idx];
                if (v.x > 0.25f && v.z > 0.25f && v.y < holeFloorY + 0.002f)
                {
                    neAvg += v;
                    neCount++;
                }
            }
            if (neCount > 0) neAvg /= neCount;
            float pocketCoord = Mathf.Clamp(Mathf.Abs(neAvg.x) * boardScale, 3.55f, 3.72f);

            // Instantiate ACTUAL carrom_board.fbx prefab under CarromBoard
            var boardInst = (GameObject)PrefabUtility.InstantiatePrefab(boardFbx, boardRoot.transform);
            boardInst.name = "carrom_board";
            boardInst.transform.localPosition = new Vector3(0f, -playTopY * boardScale, 0f);
            boardInst.transform.localRotation = Quaternion.identity;
            boardInst.transform.localScale = Vector3.one * boardScale;
            StripColliders(boardInst);

            // Align pocket triggers to carved corner holes
            Vector3[] pocketPositions =
            {
                new Vector3(-pocketCoord, 0f, -pocketCoord),
                new Vector3( pocketCoord, 0f, -pocketCoord),
                new Vector3(-pocketCoord, 0f,  pocketCoord),
                new Vector3( pocketCoord, 0f,  pocketCoord)
            };
            for (int i = 0; i < 4; i++)
            {
                var pTr = boardRoot.transform.Find($"Pocket_{i}");
                if (pTr != null)
                {
                    pTr.position = pocketPositions[i];
                    EditorUtility.SetDirty(pTr);
                }
            }

            // Use the EXACT boardScale for pieces & striker so real-world proportions match 1:1
            float rawCoinDiam = MeasureDiameterXZ(pieceFbx);
            float rawCoinHeight = MeasureHeightY(pieceFbx);
            float rawStrikerDiam = MeasureDiameterXZ(strikerFbx);
            float rawStrikerHeight = MeasureHeightY(strikerFbx);

            float pieceWorldDiam = rawCoinDiam * boardScale;
            float pieceWorldHeight = rawCoinHeight * boardScale;
            float strikerWorldDiam = rawStrikerDiam * boardScale;
            float strikerWorldHeight = rawStrikerHeight * boardScale;

            float pieceScale = boardScale;
            float strikerScale = boardScale;

            // Tighten starting rack to match real-world piece diameter
            var coinList = new List<CarromPiece>();
            var loop = Object.FindAnyObjectByType<CarromGameLoop>();
            if (loop != null && loop.coins != null) coinList.AddRange(loop.coins);

            var innerCoins = new List<CarromPiece>();
            var outerCoins = new List<CarromPiece>();
            CarromPiece queenPiece = null;
            foreach (var p in coinList)
            {
                if (p == null) continue;
                if (p.pieceType == PieceType.Queen) queenPiece = p;
                else if (p.name.Contains("_O")) outerCoins.Add(p);
                else innerCoins.Add(p);
            }
            if (queenPiece != null) queenPiece.transform.position = new Vector3(0f, pieceWorldHeight * 0.5f, 0f);
            float innerR = pieceWorldDiam * 1.03f;
            float outerR = pieceWorldDiam * 2.04f;
            for (int i = 0; i < innerCoins.Count; i++)
            {
                float a = i * (2f * Mathf.PI / Mathf.Max(1, innerCoins.Count));
                innerCoins[i].transform.position = new Vector3(Mathf.Cos(a) * innerR, pieceWorldHeight * 0.5f, Mathf.Sin(a) * innerR);
            }
            for (int i = 0; i < outerCoins.Count; i++)
            {
                float a = i * (2f * Mathf.PI / Mathf.Max(1, outerCoins.Count));
                outerCoins[i].transform.position = new Vector3(Mathf.Cos(a) * outerR, pieceWorldHeight * 0.5f, Mathf.Sin(a) * outerR);
            }

            int swappedPieces = 0;
            foreach (var piece in Object.FindObjectsByType<CarromPiece>(FindObjectsInactive.Include))
            {
                bool isStriker = piece.pieceType == PieceType.Striker;
                float targetDiam = isStriker ? strikerWorldDiam : pieceWorldDiam;
                float targetHeight = isStriker ? strikerWorldHeight : pieceWorldHeight;

                // Resize physics root to match exact real-world FBX dimensions
                piece.transform.localScale = new Vector3(targetDiam, targetHeight * 0.5f, targetDiam);
                var pPos = piece.transform.position;
                pPos.y = targetHeight * 0.5f;
                piece.transform.position = pPos;

                // Hide root primitive MeshRenderer and old striker inner ring
                var rootMr = piece.GetComponent<MeshRenderer>();
                if (rootMr != null)
                {
                    rootMr.enabled = false;
                    EditorUtility.SetDirty(rootMr);
                }
                var oldInner = piece.transform.Find("StrikerInnerRing");
                if (oldInner != null)
                {
                    oldInner.gameObject.SetActive(false);
                    EditorUtility.SetDirty(oldInner.gameObject);
                }

                // Clean up previous wrappers
                var prevVis = piece.transform.Find("VisualMesh_FBX");
                if (prevVis != null) Object.DestroyImmediate(prevVis.gameObject);
                var prevHolder = piece.transform.Find("ModelScaleAnchor");
                if (prevHolder != null) Object.DestroyImmediate(prevHolder.gameObject);

                // Cancel parent's non-uniform scale so the FBX prefab instance itself shows clean uniform boardScale!
                Vector3 ps = piece.transform.localScale;
                var anchor = new GameObject("ModelScaleAnchor");
                anchor.transform.SetParent(piece.transform, false);
                anchor.transform.localPosition = Vector3.zero;
                anchor.transform.localRotation = Quaternion.identity;
                anchor.transform.localScale = new Vector3(
                    1f / Mathf.Max(0.0001f, ps.x),
                    1f / Mathf.Max(0.0001f, ps.y),
                    1f / Mathf.Max(0.0001f, ps.z));

                var fbxAsset = isStriker ? strikerFbx : pieceFbx;
                float uScale = isStriker ? strikerScale : pieceScale;

                // Instantiate ACTUAL FBX prefab
                var inst = (GameObject)PrefabUtility.InstantiatePrefab(fbxAsset, anchor.transform);
                inst.name = isStriker ? "carrom_striker" : "carrom_piece";
                inst.transform.localPosition = Vector3.zero;
                inst.transform.localRotation = Quaternion.identity;
                inst.transform.localScale = Vector3.one * uScale;
                StripColliders(inst);

                if (!isStriker)
                {
                    Material targetMat = piece.pieceType switch
                    {
                        PieceType.White => matWhite,
                        PieceType.Black => matBlack,
                        PieceType.Queen => matQueen,
                        _ => matWhite
                    };
                    if (targetMat != null)
                    {
                        foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                        {
                            r.sharedMaterial = targetMat;
                            EditorUtility.SetDirty(r);
                        }
                    }
                }

                EditorUtility.SetDirty(piece.gameObject);
                swappedPieces++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[CarromModelSwap] Linked actual FBX prefabs! boardScale={boardScale:F3}, pieceScale={pieceScale:F3}, strikerScale={strikerScale:F3}, pocketCoord={pocketCoord:F3}, pieces={swappedPieces}");
        }

        private static float MeasureDiameterXZ(GameObject fbx)
        {
            var mf = fbx.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return 1f;
            Vector3 size = mf.sharedMesh.bounds.size;
            return Mathf.Max(size.x, size.z);
        }

        private static float MeasureHeightY(GameObject fbx)
        {
            var mf = fbx.GetComponentInChildren<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return 1f;
            return mf.sharedMesh.bounds.size.y;
        }

        private static void StripColliders(GameObject go)
        {
            foreach (var c in go.GetComponentsInChildren<Collider>(true))
            {
                Object.DestroyImmediate(c);
            }
        }
    }
}
