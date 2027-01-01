using System.IO;
using UnityEditor;
using UnityEngine;

// Points Assets/Resources/GameAudioBank.asset at the sound files below. Runs before every QubBuild build,
// so swapping a sound is just: replace the file (same name), or change its path here.
public static class GameAudioBankBuilder
{
    const string AssetPath = "Assets/Resources/GameAudioBank.asset";
    const string Music = "Assets/Audio/Background Music/";
    const string Sfx = "Assets/Audio/Gameplay Sounds/";

    [MenuItem("QUB3D/Refresh Audio Bank")]
    public static bool Refresh()
    {
        AssetDatabase.Refresh();
        if (!Directory.Exists("Assets/Resources")) AssetDatabase.CreateFolder("Assets", "Resources");
        var bank = AssetDatabase.LoadAssetAtPath<GameAudioBank>(AssetPath);
        if (bank == null)
        {
            bank = ScriptableObject.CreateInstance<GameAudioBank>();
            AssetDatabase.CreateAsset(bank, AssetPath);
        }

        bool ok = true;
        bank.menuMusic     = Load(Music + "Menu Music.wav", ref ok);
        bank.gameplayMusic = Load(Music + "Gameplay Music.wav", ref ok);
        bank.cubeDestroy   = Load(Sfx + "Cube Destroy.wav", ref ok);
        bank.cubeMoveDown  = Load(Sfx + "Cube Move Down.wav", ref ok);
        bank.cubeLand      = Load(Sfx + "Cube Land.wav", ref ok);      // Cube Move Down slowed to 0.9x
        bank.cubeMoveHoriz = Load(Sfx + "Cube Move Horis.wav", ref ok);
        bank.gameEnd       = Load(Sfx + "Game End.wav", ref ok);
        bank.destroy2x2    = Load(Sfx + "2x2 Destroy.wav", ref ok);
        bank.gainPowerup   = Load(Sfx + "Gain Powerup.wav", ref ok);
        bank.usePowerup    = Load(Sfx + "Use Powerup.wav", ref ok);

        EditorUtility.SetDirty(bank);
        AssetDatabase.SaveAssets();
        Debug.Log("[GameAudioBank] refreshed" + (ok ? "" : " WITH MISSING FILES"));
        return ok;
    }

    static AudioClip Load(string path, ref bool ok)
    {
        var clip = AssetDatabase.LoadAssetAtPath<AudioClip>(path);
        if (clip == null) { Debug.LogError("[GameAudioBank] missing audio file: " + path); ok = false; }
        return clip;
    }
}
