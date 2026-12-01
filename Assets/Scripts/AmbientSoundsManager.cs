using UnityEngine;

public class AmbientSoundsManager : MonoBehaviour
{
    [Header("Ambient Sounds")]
    public AudioSource backgroundSource;
    public AudioSource windSource;

    [Range(0f, 1f)]
    public float backgroundVolume = 0.5f;

    [Range(0f, 1f)]
    public float windVolume = 0.5f;

    private void Start()
    {
        backgroundSource.loop = true;
        windSource.loop = true;

        backgroundSource.volume = backgroundVolume;
        windSource.volume = windVolume;

        backgroundSource.Play();
        windSource.Play();
    }
}
