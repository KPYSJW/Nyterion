using Nytherion.Core.Data;
using UnityEngine;

namespace Nytherion.GamePlay.Skills
{
    /// <summary>장착한 스킬별로 재생기를 공유해 동시 적중과 추가 투사체의 음량 누적을 막습니다.</summary>
    [DisallowMultipleComponent]
    [RequireComponent(typeof(AudioSource))]
    public sealed class SkillAudio : MonoBehaviour
    {
        private SkillBase skill;
        private AudioSource source;
        private float lastCast = float.NegativeInfinity;
        private float lastImpact = float.NegativeInfinity;

        private void Awake()
        {
            skill = GetComponent<SkillBase>();
            source = GetComponent<AudioSource>();
            source.playOnAwake = false;
            source.loop = false;
            source.spatialBlend = 0f;
            source.dopplerLevel = 0f;
            source.reverbZoneMix = 0f;
        }

        internal void PlayCast()
        {
            if (!isActiveAndEnabled || skill == null || skill.skillData == null) return;
            Play(skill.skillData.castSound, skill.skillData.castSoundVolume, ref lastCast, 0.08f);
        }

        internal void PlayImpact()
        {
            if (!isActiveAndEnabled || skill == null || skill.skillData == null) return;
            Play(skill.skillData.impactSound, skill.skillData.impactSoundVolume, ref lastImpact, 0.1f);
        }

        private void Play(AudioClip clip, float volume, ref float lastTime, float interval)
        {
            if (clip == null || volume <= 0f || Time.unscaledTime - lastTime < interval) return;
            source.volume = UserSettings.GetSfxVolume();
            if (source.volume <= 0f) return;
            lastTime = Time.unscaledTime;
            source.PlayOneShot(clip, Mathf.Clamp01(volume));
        }

        private void Update()
        {
            if (source.isPlaying) source.volume = UserSettings.GetSfxVolume();
        }

        private void OnDisable()
        {
            if (source != null) source.Stop();
            lastCast = lastImpact = float.NegativeInfinity;
        }
    }
}
