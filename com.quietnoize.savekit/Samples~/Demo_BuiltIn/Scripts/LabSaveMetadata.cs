namespace QuietNoize.SaveKit.Samples.BuiltIn
{
    using System;

    /// <summary>
    /// Custom metadata stored alongside SaveKit save files for the Mini-Lab demo.
    /// </summary>
    [Serializable]
    public class LabSaveMetadata
    {
        public string SectorName;
        public string SavedAtUtc;
        public float PlaytimeSeconds;
        public int CoresCollected;
        public int Credits;
        public string KeycardName;
        public bool IsCompressed;
    }
}
