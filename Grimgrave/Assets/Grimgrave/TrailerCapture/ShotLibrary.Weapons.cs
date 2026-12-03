using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Trailer
{
    public static partial class ShotLibrary
    {
        // ---- G: The trooper's weapons, first person ---------------------------------------------

        /// <summary>Stands the player at <paramref name="feet"/> looking along <paramref name="facing"/>, hands at rest.</summary>
        private static void StandTrooper(PovDriver pov, Vector3 feet, Vector3 facing, float pitch = 4f)
        {
            pov.HeadPosition = feet + Up(1.65f);
            pov.HeadRotation = Quaternion.LookRotation(facing) * Quaternion.Euler(pitch, 0f, 0f);
            pov.Rig.Head.SetPositionAndRotation(pov.HeadPosition, pov.HeadRotation);
            pov.LeftPosition = pov.FromHead(new Vector3(-0.24f, -0.38f, 0.3f));
            pov.LeftRotation = pov.HeadRotation * Quaternion.Euler(15f, 0f, 0f);
            pov.RightPosition = pov.FromHead(new Vector3(0.24f, -0.38f, 0.3f));
            pov.RightRotation = pov.HeadRotation * Quaternion.Euler(-35f, 0f, 0f);
        }

        /// <summary>Gives the trooper a weapon, raising the tower that unlocks it first.</summary>
        private static void Equip(WeaponType weapon, int site)
        {
            var tower = Game.Database.TowerGranting(weapon);
            if (tower != null) Stage.Build(site, tower.type);
            Game.Trooper.Arsenal.Take(weapon);
        }

        /// <summary>A slight breathing sway so first-person shots never feel locked off.</summary>
        private static void Breathe(PovDriver pov, Quaternion baseRotation, float time)
        {
            pov.HeadRotation = baseRotation * Quaternion.Euler(Mathf.Sin(time * 0.9f) * 0.8f, Mathf.Sin(time * 0.6f) * 1.2f, 0f);
        }

        private static readonly Vector3 Arena = new Vector3(0f, 0f, -11f);

        static partial void WeaponShots(List<Shot> shots)
        {
            Quaternion look = Quaternion.identity;

            shots.Add(new Shot
            {
                Name = "G01_SwordSlash_POV", FirstPerson = true, Duration = 6f, Warmup = 3.2f, FieldOfView = 80f, Shake = 0f, TimeScale = 0.8f,
                Setup = c =>
                {
                    StandTrooper(c.Pov, Arena, Vector3.back, 8f);
                    look = c.Pov.HeadRotation;
                    Stage.Horde(EnemyType.Shambler, Arena + new Vector3(0f, 0f, -7f), 5, 1.5f, 70f, 41);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    Breathe(pov, look, c.Time);
                    float[] swings = { 0.8f, 1.9f, 3.0f, 4.2f };
                    float swingLength = 0.24f;
                    pov.RightPosition = pov.FromHead(new Vector3(0.25f, -0.3f, 0.3f));
                    pov.RightRotation = pov.HeadRotation * Quaternion.Euler(-40f, -10f, 0f);
                    for (int i = 0; i < swings.Length; i++)
                    {
                        float p = (c.Time - swings[i]) / swingLength;
                        float wind = (c.Time - (swings[i] - 0.3f)) / 0.3f;
                        float direction = i % 2 == 0 ? 1f : -1f;
                        if (wind >= 0f && wind < 1f)
                        {
                            float yaw = Mathf.Lerp(0f, 75f * direction, Cam.Ease(wind));
                            pov.RightPosition = pov.FromHead(Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, -0.05f, 0.4f) + new Vector3(0.12f * direction, 0.05f, 0f));
                            pov.RightRotation = pov.HeadRotation * Quaternion.Euler(-30f, yaw, 0f);
                        }
                        if (p >= 0f && p <= 1f)
                        {
                            float yaw = Mathf.Lerp(75f * direction, -75f * direction, p);
                            pov.RightPosition = pov.FromHead(Quaternion.Euler(0f, yaw, 0f) * new Vector3(0f, -0.25f + p * -0.1f, 0.45f));
                            pov.RightRotation = pov.HeadRotation * Quaternion.Euler(5f + p * 20f, yaw, -40f * direction);
                        }
                    }
                }
            });

            shots.Add(new Shot
            {
                Name = "G02_BowShot_POV", FirstPerson = true, Duration = 7f, Warmup = 2f, FieldOfView = 80f, Shake = 0f,
                Setup = c =>
                {
                    StandTrooper(c.Pov, Arena, Vector3.back);
                    look = c.Pov.HeadRotation;
                    Equip(WeaponType.Bow, 0);
                    Stage.Horde(EnemyType.Shambler, Arena + new Vector3(0f, 0f, -14f), 4, 2f, 60f, 42);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    Breathe(pov, look, c.Time);
                    pov.RightPosition = pov.FromHead(new Vector3(0.03f, -0.12f, 0.55f));
                    pov.RightRotation = pov.HeadRotation * Quaternion.Euler(-3f, 0f, 0f);
                    pov.RightAimAt = pov.HeadPosition + pov.HeadRotation * new Vector3(0f, 0.04f, 1f) * 10f;
                    var bow = pov.Rig.Right.Grip.Find("Bow/Model");
                    var rest = pov.FromHead(new Vector3(-0.24f, -0.38f, 0.3f));
                    var drawn = pov.FromHead(new Vector3(0.0f, -0.1f, 0.03f));
                    pov.LeftPosition = rest;
                    pov.LeftTrigger = 0f;
                    foreach (float start in new[] { 0.6f, 3.6f })
                    {
                        float local = c.Time - start;
                        if (local < 0f || local > 2.4f || bow == null) continue;
                        var nock = bow.TransformPoint(new Vector3(0f, 0f, -0.1f));
                        if (local < 0.45f) pov.LeftPosition = Vector3.Lerp(rest, nock, Cam.Ease(local / 0.45f));
                        else if (local < 1.4f) pov.LeftPosition = Vector3.Lerp(nock, drawn, Cam.Ease((local - 0.45f) / 0.95f));
                        else if (local < 1.85f) pov.LeftPosition = drawn;
                        else pov.LeftPosition = Vector3.Lerp(drawn, rest, Cam.Ease((local - 1.85f) / 0.55f));
                        pov.LeftTrigger = local > 0.42f && local < 1.85f ? 1f : 0f;
                    }
                }
            });

            List<Enemy> horde = null;
            shots.Add(new Shot
            {
                Name = "G03_Flamethrower_POV", FirstPerson = true, Duration = 6f, Warmup = 2.5f, FieldOfView = 80f, Shake = 0.05f,
                Setup = c =>
                {
                    StandTrooper(c.Pov, Arena, Vector3.back, 6f);
                    look = c.Pov.HeadRotation;
                    Equip(WeaponType.Flamethrower, 2);
                    horde = Stage.Horde(EnemyType.Shambler, Arena + new Vector3(0f, 0f, -9f), 9, 2.5f, 260f, 43);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    Breathe(pov, look, c.Time);
                    pov.RightPosition = pov.FromHead(new Vector3(0.14f, -0.27f, 0.42f));
                    float sweep = Mathf.Sin(c.Time * 1.3f) * 22f;
                    pov.RightAimAt = pov.HeadPosition + Quaternion.Euler(0f, sweep, 0f) * (pov.HeadRotation * Vector3.forward) * 5f + Vector3.down * 0.6f;
                    pov.RightTrigger = c.Time > 0.7f && c.Time < 5.4f ? 1f : 0f;
                    if (pov.RightTrigger > 0f) c.Jolt = 0.08f;
                }
            });

            Enemy lead = null;
            shots.Add(new Shot
            {
                Name = "G04_Crossbow_POV", FirstPerson = true, Duration = 6f, Warmup = 2.5f, FieldOfView = 70f, Shake = 0f, TimeScale = 0.6f,
                Setup = c =>
                {
                    StandTrooper(c.Pov, Arena, Vector3.back);
                    look = c.Pov.HeadRotation;
                    Equip(WeaponType.Crossbow, 0);
                    lead = Stage.Spawn(EnemyType.Hollow, Arena + new Vector3(0.5f, 0f, -14f), 80f);
                    Stage.Horde(EnemyType.Shambler, Arena + new Vector3(0f, 0f, -18f), 4, 2f, 60f, 44);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    Breathe(pov, look, c.Time);
                    var target = lead != null ? lead.HitCenter : Arena + new Vector3(0f, 1f, -10f);
                    pov.RightPosition = pov.FromHead(new Vector3(0.12f, -0.2f, 0.42f));
                    pov.RightAimAt = target;
                    pov.RightTrigger = c.Time > 1.6f && c.Time < 1.75f ? 1f : 0f;
                    c.At(1.62f, () => c.Jolt = 1.2f);
                }
            });

            foreach (var (weapon, name, site) in new[] { (WeaponType.TarBomb, "G05_TarBomb_POV", 0), (WeaponType.HolyWater, "G06_HolyWater_POV", 1) })
            {
                shots.Add(new Shot
                {
                    Name = name, FirstPerson = true, Duration = 6f, Warmup = 2.5f, FieldOfView = 80f, Shake = 0f,
                    Setup = c =>
                    {
                        StandTrooper(c.Pov, Arena, Vector3.back);
                        look = c.Pov.HeadRotation;
                        Equip(weapon, site);
                        Stage.Horde(EnemyType.Shambler, Arena + new Vector3(0f, 0f, -12f), 8, 2f, 300f, 45);
                    },
                    Tick = c =>
                    {
                        var pov = c.Pov;
                        Breathe(pov, look, c.Time);
                        var rest = pov.FromHead(new Vector3(0.24f, -0.38f, 0.3f));
                        var back = pov.FromHead(new Vector3(0.32f, -0.05f, -0.3f));
                        var release = pov.FromHead(new Vector3(0.1f, 0.25f, 0.65f));
                        Vector3 hand = rest;
                        if (c.Time > 0.6f && c.Time < 1.3f) hand = Vector3.Lerp(rest, back, Cam.Ease((c.Time - 0.6f) / 0.7f));
                        else if (c.Time >= 1.3f && c.Time < 1.45f) hand = Vector3.Lerp(back, release, (c.Time - 1.3f) / 0.15f);
                        else if (c.Time >= 1.45f) hand = Vector3.Lerp(release, rest, Cam.Ease(Mathf.Clamp01((c.Time - 1.6f) / 0.8f)));
                        pov.RightPosition = hand;
                        pov.RightRotation = pov.HeadRotation * Quaternion.Euler(-20f, 0f, 0f);
                        pov.RightTrigger = c.Time > 0.5f && c.Time < 1.44f ? 1f : 0f;
                    }
                });
            }

            shots.Add(new Shot
            {
                Name = "G07_Teleport_POV", FirstPerson = true, Duration = 7f, Warmup = 0.5f, FieldOfView = 80f, Shake = 0f,
                Setup = c =>
                {
                    StandTrooper(c.Pov, new Vector3(-8f, 0f, -20f), Vector3.forward, 12f);
                    look = c.Pov.HeadRotation;
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    var rig = pov.Rig;
                    // The rig moves on teleport; keep the head on it.
                    pov.HeadPosition = rig.FeetPosition + Up(1.65f);
                    Breathe(pov, look, c.Time);
                    pov.LeftPosition = pov.FromHead(new Vector3(-0.2f, -0.3f, 0.38f));
                    pov.LeftAimAt = pov.HeadPosition + pov.HeadRotation * new Vector3(-0.05f, 0f, 1f) * 4f + Vector3.down * 1.2f;
                    pov.RightPosition = pov.FromHead(new Vector3(0.24f, -0.38f, 0.3f));
                    pov.LeftGrip = (c.Time > 0.6f && c.Time < 2.2f) || (c.Time > 4f && c.Time < 5.6f) ? 1f : 0f;
                }
            });

            shots.Add(new Shot
            {
                Name = "G08_ArsenalGrab_POV", FirstPerson = true, Duration = 6f, Warmup = 0.5f, FieldOfView = 80f, Shake = 0f,
                Setup = c =>
                {
                    Stage.Build(0, TowerType.Executor);
                    Stage.Build(2, TowerType.ArcherOutpost);
                    var rack = FieldLayout.Armory;
                    StandTrooper(c.Pov, rack.position + rack.forward * 1.3f, -rack.forward, 28f);
                    look = c.Pov.HeadRotation;
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    Breathe(pov, look, c.Time);
                    var slot = GameObject.Find("Weapon Rack")?.transform.Find("Crossbow");
                    var rest = pov.FromHead(new Vector3(0.24f, -0.38f, 0.3f));
                    var raised = pov.FromHead(new Vector3(0.1f, -0.18f, 0.45f));
                    Vector3 hand = rest;
                    if (slot != null && c.Time < 2.2f) hand = Vector3.Lerp(rest, slot.position, Cam.Ease(Mathf.Clamp01((c.Time - 0.5f) / 1.2f)));
                    else if (c.Time >= 2.2f) hand = Vector3.Lerp(slot != null ? slot.position : rest, raised, Cam.Ease(Mathf.Clamp01((c.Time - 2.3f) / 1.1f)));
                    pov.RightPosition = hand;
                    pov.RightGrip = c.Time > 1.8f && c.Time < 1.95f ? 1f : 0f;
                    pov.RightAimAt = c.Time > 2.3f ? pov.HeadPosition + pov.HeadRotation * Vector3.forward * 6f : (Vector3?)null;
                    if (c.Time > 2.3f)
                        look = Quaternion.Slerp(look, Quaternion.LookRotation(-FieldLayout.Armory.forward) * Quaternion.Euler(5f, 0f, 0f), 0.03f);
                }
            });
        }
    }
}
