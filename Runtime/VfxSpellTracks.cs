using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.VFX;

namespace RebornFrame.Spell.Vfx
{
    /// <summary>Visual Effect Graph 轨道种类，作者 0、本地编号 2。</summary>
    public static class VfxSpellTracks
    {
        /// <summary>注册给技能包的轨道种类。</summary>
        public static readonly SpellPresentationTrackId TypeId = SpellPresentationTrackId.Combine(0, 2);

        private static readonly Dictionary<string, GameObject> Prefabs = new();
        private static readonly Dictionary<ulong, Transform> Anchors = new();

        /// <summary>登记单位身上的特效挂点。</summary>
        /// <param name="stableId">单位稳定 ID。</param>
        /// <param name="anchor">特效要跟随的变换。脱离时只取开始时的位置。</param>
        public static void BindAnchor(ulong stableId, Transform anchor)
        {
            if (stableId == 0) throw new ArgumentException("稳定 ID 不能为 0。", nameof(stableId));

            if (anchor == null) Anchors.Remove(stableId);
            else Anchors[stableId] = anchor;
        }

        /// <summary>
        ///     预先登记特效预制体。预备时优先使用这里的对象，不再从 Resources 加载。
        /// </summary>
        /// <param name="key">与轨道参数里的 prefab_key 相同的键。</param>
        /// <param name="prefab">带 VisualEffect 的预制体。</param>
        public static void RegisterPrefab(string key, GameObject prefab)
        {
            if (string.IsNullOrEmpty(key)) throw new ArgumentException("特效键不能为空。", nameof(key));

            if (prefab == null || prefab.GetComponent<VisualEffect>() == null)
                throw new ArgumentException("特效预制体需要带 VisualEffect。", nameof(prefab));

            Prefabs[key] = prefab;
        }

        /// <summary>向技能包注册新版粒子轨道。重复调用没有效果。</summary>
        public static void EnsureRegistered()
        {
            if (SpellPresentation.IsRegistered(TypeId)) return;

            SpellPresentation.Register(TypeId, new Factory());
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        private static void RegisterOnLoad()
        {
            EnsureRegistered();
        }

        private sealed class Factory : ISpellPresentationTrackFactory
        {
            public void Prepare(ReadOnlySpan<byte> parameters)
            {
                var config = VfxSpellTrackConfig.Parser.ParseFrom(parameters.ToArray());
                if (string.IsNullOrEmpty(config.PrefabKey))
                    throw new ArgumentException("新版粒子轨道没有预制体键。");

                if (Prefabs.ContainsKey(config.PrefabKey)) return;

                var prefab = Resources.Load<GameObject>(config.PrefabKey);
                if (prefab == null || prefab.GetComponent<VisualEffect>() == null)
                    throw new ArgumentException($"特效预制体 {config.PrefabKey} 不存在或没有 VisualEffect。");

                Prefabs[config.PrefabKey] = prefab;
            }

            public ISpellPresentationTrack Create(ReadOnlySpan<byte> parameters, in SpellPresentationContext context)
            {
                var config = VfxSpellTrackConfig.Parser.ParseFrom(parameters.ToArray());
                if (!Prefabs.TryGetValue(config.PrefabKey, out var prefab))
                    throw new InvalidOperationException($"特效预制体 {config.PrefabKey} 还没有预备。");

                Anchors.TryGetValue(context.OwnerStableId, out var anchor);
                var instance = anchor == null
                    ? UnityEngine.Object.Instantiate(prefab)
                    : UnityEngine.Object.Instantiate(prefab, anchor, false);
                instance.SetActive(false);
                return new Track(instance, config.Detach);
            }
        }

        private sealed class Track : ISpellPresentationTrack
        {
            private readonly bool _detach;
            private readonly GameObject _instance;

            public Track(GameObject instance, bool detach)
            {
                _instance = instance;
                _detach = detach;
            }

            public void Play()
            {
                if (_instance == null) return;

                if (_detach) _instance.transform.SetParent(null, true);

                _instance.SetActive(true);
                _instance.GetComponent<VisualEffect>().Play();
            }

            public void Stop(SpellEndReason reason)
            {
                if (_instance == null) return;

                if (Application.isPlaying) UnityEngine.Object.Destroy(_instance);
                else UnityEngine.Object.DestroyImmediate(_instance);
            }

            public void Show(int frame, bool play)
            {
                if (_instance == null) return;

                if (_detach) _instance.transform.SetParent(null, true);

                _instance.SetActive(true);
                var effect = _instance.GetComponent<VisualEffect>();
                effect.Reinit();
                var steps = frame < 0 ? 0u : (uint)frame;
                if (steps > 0 && SpellPresentation.FrameDuration > 0f)
                    effect.Simulate(SpellPresentation.FrameDuration, steps);
                effect.pause = !play;
                if (play) effect.Play();
            }
        }
    }
}
