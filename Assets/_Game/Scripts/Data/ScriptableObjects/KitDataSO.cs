using UnityEngine;

namespace LEK26.Data.ScriptableObjects
{
    /// <summary>
    /// ScriptableObject for kit (uniform) definitions including home, away, and third kits.
    /// </summary>
    [CreateAssetMenu(fileName = "NewKit", menuName = "LEK26/Kit Data", order = 5)]
    public class KitDataSO : ScriptableObject
    {
        [Header("Kit Type")]
        public string kitName = "Home Kit";
        public bool isHomeKit;
        public bool isAwayKit;
        public bool isThirdKit;

        [Header("Colors")]
        public Color jerseyColor = Color.red;
        public Color jerseySecondaryColor = Color.white;
        public Color shortsColor = Color.white;
        public Color socksColor = Color.red;

        [Header("Details")]
        public bool hasStripes;
        public bool hasHoops;
        public Color stripeColor = Color.white;
        public Color sponsorColor = Color.white;
        public Texture sponsorLogo;

        [Header("Goalkeeper Kit")]
        public Color goalkeeperJerseyColor = Color.green;
        public Color goalkeeperShortsColor = Color.black;
        public Color goalkeeperSocksColor = Color.green;

        /// <summary>
        /// Creates a default home kit from club colors.
        /// </summary>
        public static KitDataSO CreateFromClubColors(Color primary, Color secondary)
        {
            KitDataSO kit = CreateInstance<KitDataSO>();
            kit.kitName = "Home Kit";
            kit.isHomeKit = true;
            kit.jerseyColor = primary;
            kit.jerseySecondaryColor = secondary;
            kit.shortsColor = primary;
            kit.socksColor = primary;
            kit.goalkeeperJerseyColor = Color.green;
            kit.goalkeeperShortsColor = Color.black;
            kit.goalkeeperSocksColor = Color.green;
            return kit;
        }
    }
}
