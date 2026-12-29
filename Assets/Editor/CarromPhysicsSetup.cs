using System.IO;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;

namespace Carrom.Editor
{
    /// <summary>
    /// Applies the full-realism physics pass in place to ProjectSettings and Carrom.unity
    /// without rebuilding the scene or touching UI/cameras/materials.
    /// </summary>
    public static class CarromPhysicsSetup
    {
        private const string PhysDir = "Assets/Settings/Physics";
        private const string ScenePath = "Assets/Scenes/Carrom.unity";

        [MenuItem("Carrom/Apply Realism Physics")]
        public static void ApplyAll()
        {
            if (Application.isPlaying)
            {
                Debug.LogWarning("Exit Play Mode before applying Carrom physics settings.");
                return;
            }

            if (!Directory.Exists(PhysDir)) Directory.CreateDirectory(PhysDir);

            // 1. Project-wide physics precision & low bounce threshold
            Time.fixedDeltaTime = 0.01f; // 100 Hz simulation
            var timeAssets = AssetDatabase.LoadAllAssetsAtPath("ProjectSettings/TimeManager.asset");
            if (timeAssets.Length > 0)
            {
                var so = new SerializedObject(timeAssets[0]);
                var countProp = so.FindProperty("Fixed Timestep.m_Count");
                var numProp = so.FindProperty("Fixed Timestep.m_Rate.m_Numerator");
                var denProp = so.FindProperty("Fixed Timestep.m_Rate.m_Denominator");
                if (countProp != null && numProp != null && denProp != null)
                {
                    countProp.longValue = 1;
                    numProp.longValue = 100;
                    denProp.longValue = 1;
                    so.ApplyModifiedProperties();
                }
            }
            Physics.bounceThreshold = 0.15f; // allow slow taps & bank shots to rebound
            Physics.defaultSolverIterations = 10;
            Physics.defaultSolverVelocityIterations = 6;
            AssetDatabase.SaveAssets();

            // 2. Split PhysicsMaterials (Average bounceCombine gives distinct pair behavior)
            var pmCoin = GetOrCreatePhysMat(
                $"{PhysDir}/Carrom_Coin.physicMaterial",
                dynamicFriction: 0.04f,
                staticFriction: 0.04f,
                bounciness: 0.88f,
                frictionCombine: PhysicsMaterialCombine.Minimum,
                bounceCombine: PhysicsMaterialCombine.Average);

            var pmStriker = GetOrCreatePhysMat(
                $"{PhysDir}/Carrom_Striker.physicMaterial",
                dynamicFriction: 0.03f,
                staticFriction: 0.03f,
                bounciness: 0.90f,
                frictionCombine: PhysicsMaterialCombine.Minimum,
                bounceCombine: PhysicsMaterialCombine.Average);

            var pmRail = GetOrCreatePhysMat(
                $"{PhysDir}/Carrom_Rail.physicMaterial",
                dynamicFriction: 0.08f,
                staticFriction: 0.08f,
                bounciness: 0.72f,
                frictionCombine: PhysicsMaterialCombine.Minimum,
                bounceCombine: PhysicsMaterialCombine.Average);

            var pmBoard = GetOrCreatePhysMat(
                $"{PhysDir}/Carrom_Board.physicMaterial",
                dynamicFriction: 0.0f,
                staticFriction: 0.0f,
                bounciness: 0.0f,
                frictionCombine: PhysicsMaterialCombine.Minimum,
                bounceCombine: PhysicsMaterialCombine.Minimum);

            // 3. Apply in place to Carrom.unity
            var scene = EditorSceneManager.OpenScene(ScenePath, OpenSceneMode.Single);

            int piecesUpdated = 0;
            foreach (var piece in Object.FindObjectsByType<CarromPiece>(FindObjectsInactive.Include))
            {
                bool isStriker = piece.pieceType == PieceType.Striker;
                var rb = piece.GetComponent<Rigidbody>();
                var col = piece.GetComponent<Collider>();

                if (rb != null)
                {
                    rb.linearDamping = 0.08f;
                    rb.angularDamping = isStriker ? 1.2f : 1.4f;
                    rb.interpolation = RigidbodyInterpolation.Interpolate;
                    rb.collisionDetectionMode = CollisionDetectionMode.ContinuousDynamic;
                    EditorUtility.SetDirty(rb);
                }

                if (col != null)
                {
                    col.sharedMaterial = isStriker ? pmStriker : pmCoin;
                    EditorUtility.SetDirty(col);
                }

                piece.slidingDeceleration = isStriker ? 3.4f : 3.8f;
                piece.stopSpeedThreshold = 0.06f;
                piece.angularDeceleration = isStriker ? 4.0f : 4.5f;
                EditorUtility.SetDirty(piece);
                piecesUpdated++;
            }

            int railsUpdated = 0;
            foreach (var col in Object.FindObjectsByType<BoxCollider>(FindObjectsInactive.Include))
            {
                if (col.name.StartsWith("Rail"))
                {
                    col.sharedMaterial = pmRail;
                    EditorUtility.SetDirty(col);
                    railsUpdated++;
                }
                else if (col.name == "BoardSurface")
                {
                    col.sharedMaterial = pmBoard;
                    EditorUtility.SetDirty(col);
                }
            }

            int pocketsUpdated = 0;
            foreach (var pocket in Object.FindObjectsByType<CarromPocketTrigger>(FindObjectsInactive.Include))
            {
                pocket.coinCaptureRadius = 0.28f;
                pocket.strikerCaptureRadius = 0.25f;
                pocket.centerSureDropRadius = 0.12f;
                pocket.maxRimCaptureSpeed = 8.5f;
                pocket.funnelMaxSpeed = 4.2f;
                pocket.funnelPullStrength = 10f;
                EditorUtility.SetDirty(pocket);
                pocketsUpdated++;
            }

            EditorSceneManager.MarkSceneDirty(scene);
            EditorSceneManager.SaveScene(scene);
            AssetDatabase.SaveAssets();

            Debug.Log($"[CarromPhysicsSetup] Applied realism physics: pieces={piecesUpdated}, rails={railsUpdated}, pockets={pocketsUpdated}, fixedDt={Time.fixedDeltaTime}, bounceThresh={Physics.bounceThreshold}, solver={Physics.defaultSolverIterations}/{Physics.defaultSolverVelocityIterations}");
        }

        private static PhysicsMaterial GetOrCreatePhysMat(
            string path,
            float dynamicFriction,
            float staticFriction,
            float bounciness,
            PhysicsMaterialCombine frictionCombine,
            PhysicsMaterialCombine bounceCombine)
        {
            var mat = AssetDatabase.LoadAssetAtPath<PhysicsMaterial>(path);
            if (mat == null)
            {
                mat = new PhysicsMaterial(Path.GetFileNameWithoutExtension(path));
                AssetDatabase.CreateAsset(mat, path);
            }
            mat.dynamicFriction = dynamicFriction;
            mat.staticFriction = staticFriction;
            mat.bounciness = bounciness;
            mat.frictionCombine = frictionCombine;
            mat.bounceCombine = bounceCombine;
            EditorUtility.SetDirty(mat);
            return mat;
        }
    }
}
