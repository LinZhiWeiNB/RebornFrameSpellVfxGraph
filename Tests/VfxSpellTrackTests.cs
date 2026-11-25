using System.Collections.Generic;
using Google.Protobuf;
using NUnit.Framework;
using Unity.Entities;
using UnityEngine;
using UnityEngine.VFX;

namespace RebornFrame.Spell.Vfx.Tests
{
    public class VfxSpellTrackTests
    {
        private readonly List<GameObject> _objects = new();
        private SpellStartup _startup;
        private World _world;

        [TearDown]
        public void TearDown()
        {
            _startup?.Dispose();
            if (_world is { IsCreated: true }) _world.Dispose();
            SpellPresentation.Reset();
            for (var index = 0; index < _objects.Count; index++)
                if (_objects[index] != null)
                    Object.DestroyImmediate(_objects[index]);
        }

        [Test]
        public void Play_StartsPreparedPrefab()
        {
            var prefab = new GameObject("spark");
            prefab.AddComponent<VisualEffect>();
            _objects.Add(prefab);
            VfxSpellTracks.RegisterPrefab("spark", prefab);
            VfxSpellTracks.EnsureRegistered();
            SpellPresentation.SetFrameDuration(0.1f);

            _world = new World(nameof(Play_StartsPreparedPrefab));
            _startup = new SpellStartup();
            var spell = SpellId.Combine(1, 1);
            var data = new SpellModuleData
            {
                Spells =
                {
                    new SpellData
                    {
                        Id = spell.Value,
                        Activation = (int)SpellActivation.Active,
                        DurationFrames = 4,
                        PresentationTracks =
                        {
                            new SpellPresentationTrack
                            {
                                TypeId = VfxSpellTracks.TypeId.Value,
                                Parameters = new VfxSpellTrackConfig { PrefabKey = "spark" }.ToByteString()
                            }
                        }
                    }
                }
            };
            _startup.AddModuleData(data);
            _startup.Start(_world);
            var unit = _world.EntityManager.CreateEntity();
            _startup.InitializeUnit(unit, 1);
            Assert.IsTrue(SpellAccess.TryBeginCast(_world.EntityManager, spell, 1, 0));
            _startup.Tick(0);

            var effects = Object.FindObjectsByType<VisualEffect>(FindObjectsInactive.Include, FindObjectsSortMode.None);
            var alive = 0;
            for (var index = 0; index < effects.Length; index++)
            {
                if (!effects[index].gameObject.name.StartsWith("spark")) continue;

                _objects.Add(effects[index].gameObject);
                if (effects[index].gameObject.activeInHierarchy) alive++;
            }

            Assert.GreaterOrEqual(alive, 1);
        }
    }
}
