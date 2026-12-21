using UnityEngine;

namespace Christmas.GameCore.EndlessSubway
{
    /// <summary>
    /// Shared colours for the playable demo. The shader reads the fog colour globally, so the sky horizon
    /// and the fully fogged end of the track always meet in the same violet band.
    /// </summary>
    public static class SubwayDemoStyle
    {
        public static readonly Color FogColor = new Color(0.31f, 0.19f, 0.39f, 1f);
        public static readonly Color SkyZenith = new Color(0.025f, 0.035f, 0.11f, 1f);
        public static readonly Color SkyBelow = new Color(0.055f, 0.03f, 0.085f, 1f);
        public static readonly Color SunColor = new Color(1.00f, 0.52f, 0.35f, 1f);
        public static readonly Vector3 SunDirection = new Vector3(-0.30f, 0.13f, 0.94f);

        public static readonly Color TrackUnderlay = new Color(0.035f, 0.04f, 0.08f, 1f);
        public static readonly Color[] LaneSlabs =
        {
            new Color(0.105f, 0.125f, 0.215f, 1f),
            new Color(0.145f, 0.165f, 0.27f, 1f),
            new Color(0.105f, 0.125f, 0.215f, 1f),
        };
        public static readonly Color Sleeper = new Color(0.075f, 0.065f, 0.10f, 1f);
        public static readonly Color Rail = new Color(0.55f, 1.15f, 1.25f, 1f);
        public static readonly Color LaneDash = new Color(0.88f, 0.68f, 0.36f, 1f);
        public static readonly Color Sidewalk = new Color(0.085f, 0.095f, 0.16f, 1f);
        public static readonly Color Curb = new Color(0.20f, 0.21f, 0.32f, 1f);
        public static readonly Color CurbGlow = new Color(0.85f, 0.38f, 0.56f, 1f);

        public static readonly Color[] BuildingBodies =
        {
            new Color(0.12f, 0.14f, 0.24f, 1f),
            new Color(0.18f, 0.12f, 0.24f, 1f),
            new Color(0.10f, 0.16f, 0.25f, 1f),
            new Color(0.20f, 0.15f, 0.22f, 1f),
            new Color(0.13f, 0.18f, 0.22f, 1f),
        };
        public static readonly Color[] Accents =
        {
            new Color(1.00f, 0.34f, 0.75f, 1f),
            new Color(0.28f, 0.86f, 0.96f, 1f),
            new Color(1.00f, 0.62f, 0.30f, 1f),
            new Color(0.53f, 0.95f, 0.54f, 1f),
            new Color(0.63f, 0.48f, 1.00f, 1f),
            new Color(0.95f, 0.45f, 0.60f, 1f),
        };
        public static readonly Color Pole = new Color(0.12f, 0.13f, 0.20f, 1f);
        public static readonly Color LampWarm = new Color(1.00f, 0.70f, 0.35f, 1f);
        public static readonly Color LampCool = new Color(0.45f, 0.85f, 1.00f, 1f);
        public static readonly Color BillboardFrame = new Color(0.065f, 0.075f, 0.13f, 1f);
        public static readonly Color BillboardText = new Color(0.93f, 0.96f, 1.0f, 1f);
        public static readonly Color GantrySteel = new Color(0.14f, 0.16f, 0.26f, 1f);
        public static readonly Color GantryGlow = new Color(0.35f, 0.90f, 1.00f, 1f);
        public static readonly Color Beacon = new Color(1.00f, 0.30f, 0.30f, 1f);

        // Transition example panels: opaque, strongly different hues so the swing reads in one frame.
        public static readonly Color WiperLeft = new Color(1.00f, 0.31f, 0.48f, 1f);
        public static readonly Color WiperRight = new Color(0.16f, 0.82f, 0.76f, 1f);
    }
}
