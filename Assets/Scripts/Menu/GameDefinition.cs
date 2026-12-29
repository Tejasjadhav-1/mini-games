using UnityEngine;

namespace Carrom
{
    /// <summary>
    /// Modular ScriptableObject describing a game selectable from the Main Menu hub.
    /// Create new assets via Assets > Create > CarromHub > Game Definition.
    /// </summary>
    [CreateAssetMenu(fileName = "Game_New", menuName = "CarromHub/Game Definition")]
    public class GameDefinition : ScriptableObject
    {
        public string gameId = "carrom";
        public string displayName = "CARROM";
        public string sceneName = "Carrom";
        public bool isAvailable = true;
        public string comingSoonLabel = "COMING SOON";

        [Header("Supported Modes")]
        public bool supportsSolo = true;
        public bool supportsLocal2P = true;
        public bool supportsOnline = true;

        [Header("Presentation")]
        public Color accentColor = new Color(0.95f, 0.69f, 0.20f, 1f);
        [TextArea(3, 8)]
        public string howToPlayText = "Slide the striker along your baseline with A/D or the bottom slider, then drag back and release to shoot.";
    }
}
