using System.Diagnostics;
using System.IO;
using UnityEngine;
using UnityEngine.SceneManagement;
using Debug = UnityEngine.Debug;
using ThreadPriority = UnityEngine.ThreadPriority;

/// <summary>
/// Loads a scene in the background and logs how long it took, from the call to the new
/// scene's first drawn frame. While it loads, the loader gets more of each frame: a loading
/// screen is up, so nothing is lost if the old scene stutters. After the first frame the
/// defaults come back, so gameplay frames don't take hits from background loading.
/// </summary>
public static class SceneLoad
{
    // Up to 50 ms of main-thread integration per frame; Unity's default (BelowNormal) allows 4 ms.
    const ThreadPriority LoadingPriority = ThreadPriority.High;
    // Texture/mesh uploads to the GPU per frame; the quality level's default is 2 ms.
    const int LoadingUploadTimeSliceMs = 8;

    static int _loadId;
    static bool _boosted;
    static ThreadPriority _savedPriority;
    static int _savedUploadTimeSlice;

    public static void Load(string sceneName)
    {
        int id = Begin();
        Track(id, sceneName, SceneManager.LoadSceneAsync(sceneName));
    }

    public static void Load(int buildIndex)
    {
        int id = Begin();
        string sceneName = Path.GetFileNameWithoutExtension(SceneUtility.GetScenePathByBuildIndex(buildIndex));
        Track(id, sceneName, SceneManager.LoadSceneAsync(buildIndex));
    }

    static int Begin()
    {
        // A load started before the last one restored the defaults keeps the saved defaults.
        if (!_boosted)
        {
            _savedPriority = Application.backgroundLoadingPriority;
            _savedUploadTimeSlice = QualitySettings.asyncUploadTimeSlice;
            Application.backgroundLoadingPriority = LoadingPriority;
            QualitySettings.asyncUploadTimeSlice = LoadingUploadTimeSliceMs;
            _boosted = true;
        }

        return ++_loadId;
    }

    static async void Track(int id, string sceneName, AsyncOperation load)
    {
        Stopwatch clock = Stopwatch.StartNew();

        await Awaitable.FromAsyncOperation(load);
        long activatedMs = clock.ElapsedMilliseconds;

        // The new scene's Start runs next frame, then it draws.
        await Awaitable.NextFrameAsync();
        await Awaitable.EndOfFrameAsync();
        Debug.Log($"[SceneLoad] {sceneName} first frame in {clock.ElapsedMilliseconds} ms, activated in {activatedMs} ms");

        if (id == _loadId)
            RestoreDefaults();
    }

    static void RestoreDefaults()
    {
        Application.backgroundLoadingPriority = _savedPriority;
        QualitySettings.asyncUploadTimeSlice = _savedUploadTimeSlice;
        _boosted = false;
    }
}
