using UnityEngine;

// Which clip plays for which event. Filled in automatically by Assets/Editor/GameAudioBankBuilder.cs
// from the file paths listed there (runs before every build), saved as Assets/Resources/GameAudioBank.asset.
public class GameAudioBank : ScriptableObject
{
    [Header("Music")]
    public AudioClip menuMusic;
    public AudioClip gameplayMusic;

    [Header("Gameplay")]
    public AudioClip cubeDestroy;
    public AudioClip cubeMoveDown;
    public AudioClip cubeLand;
    public AudioClip cubeMoveHoriz;
    public AudioClip gameEnd;

    [Header("Powerups")]
    public AudioClip destroy2x2;
    public AudioClip gainPowerup;
    public AudioClip usePowerup;
}
