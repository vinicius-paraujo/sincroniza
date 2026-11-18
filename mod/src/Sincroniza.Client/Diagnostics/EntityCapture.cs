using System;
using System.Collections;
using System.Collections.Generic;
using System.Linq;
using System.Reflection;
using Hkmp.Api.Client;
using UnityEngine;

namespace Sincroniza.Client.Diagnostics
{
    /// <summary>Reads both native and replica bodies by HKMP entity ID, without changing any simulation state.</summary>
    internal sealed class EntityCapture
    {
        private readonly object _entities;
        private readonly FieldInfo _entries;
        private readonly PropertyInfo _objects, _type, _host, _client;
        private readonly FieldInfo _controlled;
        public EntityCapture(IClientManager manager)
        {
            _entities = Field(manager.GetType(), "_entityManager").GetValue(manager);
            _entries = Field(_entities.GetType(), "_entities");
            var entityType = _entries.FieldType.GetGenericArguments()[1];
            _objects = entityType.GetProperty("Object"); _type = entityType.GetProperty("Type");
            _host = _objects.PropertyType.GetProperty("Host"); _client = _objects.PropertyType.GetProperty("Client");
            _controlled = Field(entityType, "_isControlled");
        }
        private static FieldInfo Field(Type type, string name)
        {
            for (; type != null; type = type.BaseType)
            {
                var field = type.GetField(name, BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public);
                if (field != null) return field;
            }
            throw new MissingFieldException(name);
        }
        public bool InvalidPosition { get; private set; }
        public object Read(out int total)
        {
            InvalidPosition = false;
            var entries = (IDictionary)_entries.GetValue(_entities);
            total = entries.Count;
            var result = new List<object>();
            foreach (DictionaryEntry entry in entries)
            {
                if (result.Count >= 256) break;
                var pair = _objects.GetValue(entry.Value, null);
                result.Add(new
                {
                    id = (ushort)entry.Key,
                    type = _type.GetValue(entry.Value, null).ToString(),
                    controlled = (bool)_controlled.GetValue(entry.Value),
                    host = Body((GameObject)_host.GetValue(pair, null)),
                    replica = Body((GameObject)_client.GetValue(pair, null))
                });
            }
            return result;
        }
        private object Body(GameObject body)
        {
            if (body == null) return null;
            var position = body.transform.position;
            if (!Core.Diagnostics.FlightBuffer.Finite(position.x) || !Core.Diagnostics.FlightBuffer.Finite(position.y)) InvalidPosition = true;
            var health = body.GetComponent<HealthManager>();
            var physics = body.GetComponent<Rigidbody2D>();
            var animator = body.GetComponent<tk2dSpriteAnimator>();
            return new
            {
                name = body.name,
                active = body.activeInHierarchy,
                selfActive = body.activeSelf,
                x = position.x,
                y = position.y,
                hp = health == null ? (int?)null : health.hp,
                invincible = health != null && health.IsInvincible,
                vx = physics == null ? 0 : physics.velocity.x,
                vy = physics == null ? 0 : physics.velocity.y,
                kinematic = physics != null && physics.isKinematic,
                animation = animator?.CurrentClip?.name,
                colliders = body.GetComponentsInChildren<Collider2D>(true).Take(16).Select(c => new
                {
                    enabled = c.enabled,
                    active = c.gameObject.activeInHierarchy,
                    trigger = c.isTrigger
                }).ToArray(),
                damage = body.GetComponentsInChildren<DamageHero>(true).Take(16).Select(d => new
                {
                    enabled = d.enabled,
                    active = d.gameObject.activeInHierarchy,
                    amount = d.damageDealt
                }).ToArray(),
                fsms = body.GetComponentsInChildren<PlayMakerFSM>(true).Take(16).Select(f => new
                {
                    name = f.FsmName,
                    state = f.ActiveStateName,
                    enabled = f.enabled,
                    targets = f.FsmVariables.GameObjectVariables.Where(v => v.Name == "Hero" || v.Name == "Knight" || v.Name == "Target")
                        .Select(v => new
                        {
                            variable = v.Name,
                            present = v.Value != null,
                            local = HeroController.instance != null && v.Value == HeroController.instance.gameObject,
                            x = v.Value == null ? 0 : v.Value.transform.position.x,
                            y = v.Value == null ? 0 : v.Value.transform.position.y
                        }).ToArray()
                }).ToArray()
            };
        }
    }
}
