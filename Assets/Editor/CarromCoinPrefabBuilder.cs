using System.Collections.Generic;
using System.IO;
using Unity.Netcode;
using Unity.Netcode.Components;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Carrom.Editor
{
    /// <summary>
    /// Creates a reusable base prefab (Assets/Prefabs/CarromCoin.prefab) linked to carrom_piece.fbx,
    /// plus White, Black, and Queen Prefab Variants, and replaces all 19 scene coins in Carrom.unity
    /// while preserving positions, names, CarromGameLoop.coins references, and unique NGO scene hashes.
    /// </summary>
    public static class CarromCoinPrefabBuilder
    {
        private const string PrefabDir = "Assets/Prefabs";
        private const string BasePath = PrefabDir + "/CarromCoin.prefab";
        private const string WhitePath = PrefabDir + "/CarromCoin_White.prefab";
        private const string BlackPath = PrefabDir + "/CarromCoin_Black.prefab";
        private const string QueenPath = PrefabDir + "/CarromCoin_Queen.prefab";
        private const string PieceFbxPath = "Assets/Models/carrom_piece.fbx";
        private const string ScenePath = "Assets/Scenes/Carrom.unity";

        [MenuItem("Carrom/Build Coin Prefab & Replace Scene Coins")]
        public static void BuildAndReplace()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before building coin prefabs.");
                return;
            }

            var pieceFbx = AssetDatabase.LoadAssetAtPath<GameObject>(PieceFbxPath);
            if (pieceFbx == null)
            {
                Debug.LogError($"[CarromCoinPrefabBuilder] Missing {PieceFbxPath}");
                return;
            }

            var matWhite = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinWhite.mat");
            var matBlack = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_CoinBlack.mat");
            var matQueen = AssetDatabase.LoadAssetAtPath<Material>("Assets/Materials/Mat_QueenRed.mat");

            if (!Directory.Exists(PrefabDir)) Directory.CreateDirectory(PrefabDir);

            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);
            var loop = Object.FindAnyObjectByType<CarromGameLoop>();
            if (loop == null || loop.coins == null || loop.coins.Count == 0)
            {
                Debug.LogError("[CarromCoinPrefabBuilder] CarromGameLoop.coins is missing or empty.");
                return;
            }

            // Pick a representative existing coin to copy exact tuned physics & NGO settings
            CarromPiece sample = null;
            foreach (var c in loop.coins)
            {
                if (c != null && c.pieceType == PieceType.White) { sample = c; break; }
            }
            if (sample == null) sample = loop.coins[0];

            var sampleSc = sample.GetComponent<SphereCollider>();
            var sampleRb = sample.GetComponent<Rigidbody>();
            var sampleNt = sample.GetComponent<NetworkTransform>();
            var sampleChild = sample.transform.Find("ModelScaleAnchor/carrom_piece");
            var sampleAnchor = sample.transform.Find("ModelScaleAnchor");

            Vector3 coinRootScale = sample.transform.localScale;
            Vector3 anchorScale = sampleAnchor != null ? sampleAnchor.localScale : new Vector3(
                1f / Mathf.Max(0.0001f, coinRootScale.x),
                1f / Mathf.Max(0.0001f, coinRootScale.y),
                1f / Mathf.Max(0.0001f, coinRootScale.z));
            Vector3 fbxScale = sampleChild != null ? sampleChild.localScale : Vector3.one * 10.6698f;

            // 1. Build clean Base Prefab (no dead primitive MeshFilter/MeshRenderer, nested carrom_piece.fbx link preserved)
            var baseGo = new GameObject("CarromCoin");
            baseGo.transform.localScale = coinRootScale;

            var sc = baseGo.AddComponent<SphereCollider>();
            if (sampleSc != null) EditorUtility.CopySerialized(sampleSc, sc);

            var rb = baseGo.AddComponent<Rigidbody>();
            if (sampleRb != null) EditorUtility.CopySerialized(sampleRb, rb);

            var cp = baseGo.AddComponent<CarromPiece>();
            EditorUtility.CopySerialized(sample, cp);
            cp.pieceType = PieceType.White;

            var no = baseGo.AddComponent<NetworkObject>();
            var sampleNo = sample.GetComponent<NetworkObject>();
            if (sampleNo != null)
            {
                no.AlwaysReplicateAsRoot = sampleNo.AlwaysReplicateAsRoot;
                no.SynchronizeTransform = sampleNo.SynchronizeTransform;
                no.ActiveSceneSynchronization = sampleNo.ActiveSceneSynchronization;
                no.SceneMigrationSynchronization = sampleNo.SceneMigrationSynchronization;
                no.SpawnWithObservers = sampleNo.SpawnWithObservers;
                no.DontDestroyWithOwner = sampleNo.DontDestroyWithOwner;
                no.AutoObjectParentSync = sampleNo.AutoObjectParentSync;
                no.SyncOwnerTransformWhenParented = sampleNo.SyncOwnerTransformWhenParented;
                no.AllowOwnerToParent = sampleNo.AllowOwnerToParent;
            }

            var nt = baseGo.AddComponent<NetworkTransform>();
            if (sampleNt != null)
            {
                nt.Interpolate = sampleNt.Interpolate;
                nt.UseUnreliableDeltas = sampleNt.UseUnreliableDeltas;
                nt.UseHalfFloatPrecision = sampleNt.UseHalfFloatPrecision;
                nt.SyncPositionX = sampleNt.SyncPositionX;
                nt.SyncPositionY = sampleNt.SyncPositionY;
                nt.SyncPositionZ = sampleNt.SyncPositionZ;
                nt.SyncRotAngleX = sampleNt.SyncRotAngleX;
                nt.SyncRotAngleY = sampleNt.SyncRotAngleY;
                nt.SyncRotAngleZ = sampleNt.SyncRotAngleZ;
                nt.SyncScaleX = sampleNt.SyncScaleX;
                nt.SyncScaleY = sampleNt.SyncScaleY;
                nt.SyncScaleZ = sampleNt.SyncScaleZ;
                nt.PositionThreshold = sampleNt.PositionThreshold;
                nt.RotAngleThreshold = sampleNt.RotAngleThreshold;
            }

            var anchorGo = new GameObject("ModelScaleAnchor");
            anchorGo.transform.SetParent(baseGo.transform, false);
            anchorGo.transform.localPosition = Vector3.zero;
            anchorGo.transform.localRotation = Quaternion.identity;
            anchorGo.transform.localScale = anchorScale;

            var fbxInst = (GameObject)PrefabUtility.InstantiatePrefab(pieceFbx, anchorGo.transform);
            fbxInst.name = "carrom_piece";
            fbxInst.transform.localPosition = Vector3.zero;
            fbxInst.transform.localRotation = Quaternion.identity;
            fbxInst.transform.localScale = fbxScale;
            foreach (var col in fbxInst.GetComponentsInChildren<Collider>(true))
                Object.DestroyImmediate(col);
            if (matWhite != null)
            {
                foreach (var r in fbxInst.GetComponentsInChildren<Renderer>(true))
                    r.sharedMaterial = matWhite;
            }

            var basePrefab = PrefabUtility.SaveAsPrefabAsset(baseGo, BasePath);
            Object.DestroyImmediate(baseGo);

            // 2. Build White, Black, and Queen Prefab Variants
            var whiteVariant = CreateVariant(basePrefab, WhitePath, PieceType.White, matWhite);
            var blackVariant = CreateVariant(basePrefab, BlackPath, PieceType.Black, matBlack);
            var queenVariant = CreateVariant(basePrefab, QueenPath, PieceType.Queen, matQueen);

            // 3. Replace all 19 scene coin objects with variant prefab instances
            var newCoins = new List<CarromPiece>(loop.coins.Count);
            var oldObjects = new List<GameObject>(loop.coins.Count);

            foreach (var oldCoin in loop.coins)
            {
                if (oldCoin == null) continue;
                var parent = oldCoin.transform.parent;
                string coinName = oldCoin.name;
                Vector3 pos = oldCoin.transform.position;
                Quaternion rot = oldCoin.transform.rotation;
                int siblingIdx = oldCoin.transform.GetSiblingIndex();

                GameObject variant = oldCoin.pieceType switch
                {
                    PieceType.White => whiteVariant,
                    PieceType.Black => blackVariant,
                    PieceType.Queen => queenVariant,
                    _ => whiteVariant
                };

                var newGo = (GameObject)PrefabUtility.InstantiatePrefab(variant, parent);
                newGo.name = coinName;
                newGo.transform.position = pos;
                newGo.transform.rotation = rot;
                newGo.transform.SetSiblingIndex(siblingIdx);

                // Ensure fresh scene-unique NGO GlobalObjectIdHash will be generated on save
                var newPiece = newGo.GetComponent<CarromPiece>();
                newCoins.Add(newPiece);
                oldObjects.Add(oldCoin.gameObject);
            }

            loop.coins = newCoins;
            EditorUtility.SetDirty(loop);

            foreach (var oldGo in oldObjects)
                Object.DestroyImmediate(oldGo);

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();
            AssetDatabase.Refresh();

            Debug.Log($"[CarromCoinPrefabBuilder] Created {BasePath} + 3 variants and replaced {newCoins.Count} scene coins.");
        }

        private static GameObject CreateVariant(GameObject basePrefab, string path, PieceType type, Material mat)
        {
            var inst = (GameObject)PrefabUtility.InstantiatePrefab(basePrefab);
            var cp = inst.GetComponent<CarromPiece>();
            if (cp != null) cp.pieceType = type;

            if (mat != null)
            {
                foreach (var r in inst.GetComponentsInChildren<Renderer>(true))
                {
                    r.sharedMaterial = mat;
                    EditorUtility.SetDirty(r);
                }
            }

            var variant = PrefabUtility.SaveAsPrefabAsset(inst, path);
            Object.DestroyImmediate(inst);
            return variant;
        }
    }
}
