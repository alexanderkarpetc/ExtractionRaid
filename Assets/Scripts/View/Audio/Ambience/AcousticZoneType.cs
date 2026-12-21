namespace View.Audio.Ambience
{
    /// <summary>Acoustic character of the space around the listener. Drives ambience layer volumes.</summary>
    public enum AcousticZoneType
    {
        Outdoor = 0,
        IndoorSmall = 1,
        IndoorLarge = 2,
        Underground = 3,
    }

    /// <summary>
    /// Who authored a zone. Manual zones are placed by a designer and always win over generated
    /// building volumes; generators must never overwrite or delete Manual zones.
    /// </summary>
    public enum AmbienceZoneOrigin
    {
        Manual = 0,
        Generated = 1,
    }
}
