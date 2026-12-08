using System.Collections.Generic;
using UnityEngine;

namespace ProfileTest
{
    public partial class AudioManager : MonoBehaviour
    {
        public static AudioManager I { get; private set; }

        const int VoiceCount = 24;
        readonly Dictionary<string, AudioClip> clips = new Dictionary<string, AudioClip>();
        AudioSource[] voices;
        int nextVoice;
        AudioSource music;

        void Awake()
        {
            I = this;
            voices = new AudioSource[VoiceCount];
            for (int i = 0; i < VoiceCount; i++)
            {
                var go = new GameObject("Voice_" + i);
                go.transform.SetParent(transform, false);
                var src = go.AddComponent<AudioSource>();
                src.playOnAwake = false;
                src.rolloffMode = AudioRolloffMode.Linear;
                src.minDistance = 2f;
                src.maxDistance = 60f;
                voices[i] = src;
            }

            music = gameObject.AddComponent<AudioSource>();
            music.loop = true;
            music.spatialBlend = 0f;
            music.volume = 0.35f;
            music.clip = Clip("MUS_Ambient_Loop");
            if (music.clip != null) music.Play();
        }

        void OnDestroy()
        {
            if (I == this) I = null;
        }

        AudioClip Clip(string name)
        {
            if (clips.TryGetValue(name, out var c)) return c;
            c = Resources.Load<AudioClip>("Audio/" + name);
            clips[name] = c;
            return c;
        }

        /// <summary>효과음 재생. spatial=false 면 2D(플레이어 자신의 총소리 등).</summary>
        public void Play(string name, Vector3 position, float volume = 1f, float pitch = 1f, bool spatial = true)
        {
#if PT_UNOPTIMIZED
            if (!Opt.Pooling || !Opt.CachedLookups)
            {
                LegacyPlay(name, position, volume, pitch, spatial);
                return;
            }
#endif
            var clip = Clip(name);
            if (clip == null) return;
            var src = voices[nextVoice];
            nextVoice = (nextVoice + 1) % VoiceCount;
            src.transform.position = position;
            src.spatialBlend = spatial ? 1f : 0f;
            src.pitch = pitch;
            src.volume = volume;
            src.clip = clip;
            src.Play();
        }
    }
}
