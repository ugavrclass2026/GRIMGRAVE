using System.Collections.Generic;
using System.Linq;
using Grimgrave.Audio;
using Grimgrave.Core;
using Grimgrave.Enemies;
using Grimgrave.World;
using UnityEngine;

namespace Grimgrave.Trailer
{
    /// <summary>
    /// Every scripted trailer shot. Names start with a group letter so groups can be captured separately:
    /// A atmosphere, B enemies, C commander, D hand-offs between roles, E events and the finale,
    /// F towers, G trooper weapons.
    /// </summary>
    public static partial class ShotLibrary
    {
        private static readonly Vector3 MoonDirection = new Vector3(0.3f, 0.45f, 0.85f).normalized;

        public static IEnumerable<Shot> All() =>
            Atmosphere().Concat(Enemies()).Concat(CommanderShots()).Concat(Handoffs()).Concat(Events())
                .Concat(TowerGroup()).Concat(WeaponGroup());

        private static Vector3 Up(float y) => new Vector3(0f, y, 0f);

        // ---- A: Atmosphere ----------------------------------------------------------------------

        private static IEnumerable<Shot> Atmosphere()
        {
            yield return new Shot
            {
                Name = "A01_MoonOverChapel", Duration = 8f, FieldOfView = 45f, Shake = 0.08f,
                Tick = c =>
                {
                    float t = Cam.Ease(c.T);
                    var position = Vector3.Lerp(new Vector3(-6f, 0.9f, -27f), new Vector3(-2.5f, 8.5f, -31f), t);
                    var look = Vector3.Lerp(position + MoonDirection * 100f, new Vector3(0f, 10f, 0f), Cam.Ease(Mathf.Clamp01(c.T * 1.3f - 0.15f)));
                    c.LookFrom(position, look);
                }
            };

            yield return new Shot
            {
                Name = "A02_ChapelDoor", Duration = 7f, FieldOfView = 50f, Shake = 0.1f,
                Tick = c => Cam.Dolly(c, new Vector3(5f, 1.8f, 23f), new Vector3(2.4f, 2.4f, 15.5f), new Vector3(0f, 4.5f, 3f), new Vector3(0f, 3.2f, 3f))
            };

            List<Enemy> horde = null;
            yield return new Shot
            {
                Name = "A03_FromTheTrees", Duration = 7f, Warmup = 3.5f, FieldOfView = 55f, Shake = 0.35f, TimeScale = 0.85f,
                Setup = c => horde = Stage.Horde(EnemyType.Shambler, new Vector3(2f, 0f, 34f), 9, 3f, 400f),
                Tick = c =>
                {
                    var position = Vector3.Lerp(new Vector3(1.2f, 1.1f, 22.5f), new Vector3(1.6f, 0.9f, 19f), Cam.Ease(c.T));
                    c.LookFrom(position, Stage.Centroid(horde) + Up(1.2f));
                }
            };

            List<Enemy> wraiths = null;
            yield return new Shot
            {
                Name = "A04_GraveyardDrift", Duration = 7f, Warmup = 4f, FieldOfView = 50f, Shake = 0.12f,
                Setup = c => wraiths = Stage.Horde(EnemyType.Wraith, new Vector3(14f, 0f, 33f), 5, 3f, 400f),
                Tick = c =>
                {
                    var position = Vector3.Lerp(new Vector3(5f, 1.3f, 8f), new Vector3(13f, 1.3f, 6f), Cam.Ease(c.T));
                    c.LookFrom(position, Vector3.Lerp(new Vector3(12f, 1.5f, 22f), Stage.Centroid(wraiths) + Up(1.2f), 0.6f));
                }
            };

            yield return new Shot
            {
                Name = "A05_WaveBell", Duration = 7f, FieldOfView = 55f, Shake = 0.15f,
                Tick = c =>
                {
                    Cam.Orbit(c, Vector3.zero, 10f, 1f, 25f, 5f, Up(12f));
                    c.At(0.8f, Stage.StartWave);
                    if (c.Time > 0.8f && c.Time < 1.4f) c.Jolt = 0.6f * (1.4f - c.Time);
                }
            };
        }

        // ---- B: Enemies -------------------------------------------------------------------------

        private static IEnumerable<Shot> Enemies()
        {
            List<Enemy> horde = null;
            yield return new Shot
            {
                Name = "B01_ShamblerHorde", Duration = 7f, Warmup = 6f, FieldOfView = 50f, Shake = 0.3f, TimeScale = 0.85f,
                Setup = c => horde = Stage.Horde(EnemyType.Shambler, new Vector3(0f, 0f, 33f), 18, 5f, 400f, 3),
                Tick = c =>
                {
                    var position = Vector3.Lerp(new Vector3(0.5f, 0.7f, 16f), new Vector3(0.3f, 0.6f, 12.5f), Cam.Ease(c.T));
                    c.LookFrom(position, Stage.Centroid(horde) + Up(1.3f));
                }
            };

            Enemy giga = null;
            yield return new Shot
            {
                Name = "B02_GigaShambler", Duration = 8f, Warmup = 9f, FieldOfView = 42f, Shake = 0.2f,
                Setup = c => giga = Stage.Spawn(EnemyType.GigaShambler, new Vector3(-6f, 0f, 33f), 1e5f),
                Tick = c =>
                {
                    var position = Vector3.Lerp(new Vector3(-3.2f, 0.35f, 22f), new Vector3(-3.7f, 0.45f, 23.2f), Cam.Ease(c.T));
                    c.LookFrom(position, giga.transform.position + Up(3.2f));
                    for (int step = 0; step < 8; step++)
                        c.At(0.4f + step * 1.15f, () => c.Jolt = 0.9f);
                }
            };

            List<Enemy> wraiths = null;
            yield return new Shot
            {
                Name = "B03_WraithSwarm", Duration = 6f, Warmup = 3f, FieldOfView = 55f, Shake = 0.2f,
                Setup = c => wraiths = Stage.Horde(EnemyType.Wraith, new Vector3(-20f, 0f, 33f), 7, 3f, 400f, 5),
                Tick = c =>
                {
                    var center = Stage.Centroid(wraiths);
                    float angle = Mathf.Lerp(-40f, 50f, Cam.Ease(c.T)) * Mathf.Deg2Rad;
                    var offset = new Vector3(Mathf.Sin(angle), 0f, -Mathf.Cos(angle)) * 6.5f + Up(1.8f);
                    Cam.Chase(c, center + offset, center + Up(1.2f), 6f);
                }
            };

            var hollows = new List<Enemy>();
            yield return new Shot
            {
                Name = "B04_HollowMarch", Duration = 7f, Warmup = 4f, FieldOfView = 40f, Shake = 0.15f,
                Setup = c =>
                {
                    for (int i = 0; i < 5; i++) hollows.Add(Stage.Spawn(EnemyType.Hollow, new Vector3(-33f, 0f, -6f + i * 2.2f), 1e5f));
                },
                Tick = c =>
                {
                    var center = Stage.Centroid(hollows);
                    Cam.Chase(c, center + new Vector3(2.5f, 1.3f, -7.5f), center + Up(1.3f), 3f);
                }
            };

            List<Enemy> spiders = null;
            yield return new Shot
            {
                Name = "B05_SpiderSwarm", Duration = 5f, Warmup = 3f, FieldOfView = 60f, Shake = 0.25f, TimeScale = 0.5f,
                Setup = c =>
                {
                    Object.FindAnyObjectByType<XR.XRRig>().TeleportTo(new Vector3(0f, 0f, 6f));
                    spiders = Stage.Horde(EnemyType.Spider, new Vector3(1f, 0f, 33f), 14, 3f, 400f, 7);
                },
                Tick = c =>
                {
                    var position = Vector3.Lerp(new Vector3(2.2f, 0.22f, 15f), new Vector3(2.0f, 0.25f, 13f), Cam.Ease(c.T));
                    c.LookFrom(position, Vector3.Lerp(new Vector3(0f, 0.3f, 20f), Stage.Centroid(spiders) + Up(0.3f), 0.7f));
                }
            };

            Enemy gargoyle = null;
            yield return new Shot
            {
                Name = "B06_GargoyleStrike", Duration = 7f, Warmup = 1.5f, FieldOfView = 42f, Shake = 0.2f,
                Setup = c =>
                {
                    Stage.Build(5, TowerType.ArcherOutpost);
                    gargoyle = Stage.Spawn(EnemyType.Gargoyle, Game.Towers.Sites[5].Position + new Vector3(10f, 0f, 16f), 1e5f);
                },
                Tick = c =>
                {
                    var body = gargoyle.transform.position;
                    var tower = Game.Towers.Sites[5].Position;
                    var away = body - tower;
                    away.y = 0f;
                    away = away.sqrMagnitude > 0.01f ? away.normalized : Vector3.forward;
                    var side = Vector3.Cross(Vector3.up, away);
                    float swing = Mathf.Lerp(-1f, 1f, Cam.Ease(c.T));
                    var position = body + away * 4.2f + side * (1.6f * swing) + Up(0.9f);
                    Cam.Chase(c, position, Vector3.Lerp(body + Up(0.3f), tower + Up(2f), 0.35f), 5f);
                }
            };
        }

        // ---- C: Commander -----------------------------------------------------------------------

        /// <summary>Fills the field so the commander's map is alive with pieces and marching enemies.</summary>
        private static void PopulateMap()
        {
            Stage.Build(0, TowerType.ArcherOutpost);
            Stage.Build(2, TowerType.Scorcher);
            Stage.Build(3, TowerType.WallOutpost);
            Stage.Build(4, TowerType.WallOutpost);
            Stage.Build(5, TowerType.HolyFountain);
            Stage.Horde(EnemyType.Shambler, new Vector3(0f, 0f, 31f), 14, 4f, 2000f, 11);
            Stage.Horde(EnemyType.Wraith, new Vector3(28f, 0f, 18f), 5, 3f, 2000f, 12);
            Stage.Horde(EnemyType.Hollow, new Vector3(-31f, 0f, -10f), 3, 2f, 5000f, 13);
        }

        private static Vector3 MapCenter => Stage.Map.transform.position;

        private static void SeatHead(PovDriver pov, float pitch = 38f)
        {
            pov.HeadPosition = FieldLayout.CommanderSeat.position + Up(1.15f);
            pov.HeadRotation = FieldLayout.CommanderSeat.rotation * Quaternion.Euler(pitch, 0f, 0f);
            pov.LeftPosition = pov.FromHead(new Vector3(-0.22f, -0.38f, 0.3f));
            pov.LeftRotation = pov.HeadRotation * Quaternion.Euler(20f, 0f, 0f);
            pov.RightPosition = pov.FromHead(new Vector3(0.22f, -0.38f, 0.3f));
            pov.RightRotation = pov.HeadRotation * Quaternion.Euler(20f, 0f, 0f);
        }

        private static IEnumerable<Shot> CommanderShots()
        {
            yield return new Shot
            {
                Name = "C01_WarRoom", Role = PlayerRole.Commander, Duration = 8f, Warmup = 2f, FieldOfView = 50f, Shake = 0.08f,
                Setup = c => PopulateMap(),
                Tick = c =>
                {
                    var room = FieldLayout.StrategyRoomPosition;
                    Cam.Dolly(c, room + new Vector3(2.4f, 2.7f, 2.8f), room + new Vector3(1.0f, 1.55f, -0.9f),
                        MapCenter + new Vector3(0f, 0.3f, 0.5f), MapCenter);
                }
            };

            yield return new Shot
            {
                Name = "C02_MapOverhead", Role = PlayerRole.Commander, Duration = 8f, Warmup = 3f, FieldOfView = 45f, Shake = 0.05f,
                Setup = c => PopulateMap(),
                Tick = c =>
                {
                    float t = Cam.Ease(c.T);
                    var offset = Quaternion.Euler(0f, Mathf.Lerp(-10f, 25f, t), 0f) * new Vector3(0f, Mathf.Lerp(1.15f, 0.75f, t), -0.3f);
                    c.LookFrom(MapCenter + offset, MapCenter + new Vector3(0f, 0f, 0.05f));
                }
            };

            yield return new Shot
            {
                Name = "C03_OrderTower_POV", Role = PlayerRole.Commander, FirstPerson = true, Duration = 7f, Warmup = 1.5f,
                FieldOfView = 72f, Shake = 0f,
                Setup = c =>
                {
                    PopulateMap();
                    SeatHead(c.Pov);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    var ruin = Stage.OnMap(Game.Towers.Sites[1].Position) + Up(0.02f);
                    var rest = pov.FromHead(new Vector3(0.22f, -0.38f, 0.3f));
                    var pointing = pov.FromHead(new Vector3(0.14f, -0.27f, 0.42f));
                    pov.RightPosition = Vector3.Lerp(rest, pointing, Cam.Ease(Mathf.Clamp01(c.Time / 1f)));
                    var button = FindButton("Archer");
                    Vector3 aim = ruin;
                    if (button != null && c.Time > 1.6f && c.Time < 3.2f)
                        aim = Vector3.Lerp(ruin, button.transform.position, Cam.Ease(Mathf.Clamp01((c.Time - 1.6f) / 0.8f)));
                    pov.RightAimAt = aim;
                    pov.RightTrigger = (c.Time > 1.3f && c.Time < 1.45f) || (c.Time > 2.7f && c.Time < 2.85f) ? 1f : 0f;
                    pov.HeadRotation = FieldLayout.CommanderSeat.rotation *
                                       Quaternion.Euler(38f + Mathf.Sin(c.Time * 0.7f) * 1.5f, 4f + Mathf.Sin(c.Time * 0.5f) * 3f, 0f);
                }
            };

            Vector3 moveTarget = new Vector3(16f, 0f, -2f);
            yield return new Shot
            {
                Name = "C04_MoveTower_POV", Role = PlayerRole.Commander, FirstPerson = true, Duration = 7f, Warmup = 1.5f,
                FieldOfView = 72f, Shake = 0f,
                Setup = c =>
                {
                    PopulateMap();
                    SeatHead(c.Pov, 42f);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    var piece = Stage.OnMap(new Vector3(10.46f, 0f, 3.4f)) + Up(0.03f);
                    var target = Stage.OnMap(moveTarget) + Up(0.05f);
                    var rest = pov.FromHead(new Vector3(0.22f, -0.38f, 0.3f));
                    Vector3 hand;
                    if (c.Time < 1.2f) hand = Vector3.Lerp(rest, piece, Cam.Ease(c.Time / 1.2f));
                    else if (c.Time < 1.5f) hand = piece;
                    else if (c.Time < 3.7f)
                    {
                        float u = Cam.Ease((c.Time - 1.5f) / 2.2f);
                        hand = Vector3.Lerp(piece, target, u) + Up(Mathf.Sin(u * Mathf.PI) * 0.12f);
                    }
                    else hand = Vector3.Lerp(target, rest, Cam.Ease(Mathf.Clamp01((c.Time - 4.2f) / 1.2f)));
                    pov.RightPosition = hand;
                    pov.RightRotation = pov.HeadRotation * Quaternion.Euler(35f, 0f, 0f);
                    pov.RightAimAt = null;
                    pov.RightGrip = c.Time > 1.3f && c.Time < 3.9f ? 1f : 0f;
                    var focus = Vector3.Lerp(piece, target, Cam.Ease(Mathf.Clamp01((c.Time - 1.3f) / 2.6f)));
                    pov.HeadRotation = Quaternion.Slerp(pov.HeadRotation, Quaternion.LookRotation(focus - pov.HeadPosition), 0.04f);
                }
            };

            yield return new Shot
            {
                Name = "C05_MapPing_POV", Role = PlayerRole.Commander, FirstPerson = true, Duration = 5f, Warmup = 1.5f,
                FieldOfView = 72f, Shake = 0f,
                Setup = c =>
                {
                    PopulateMap();
                    SeatHead(c.Pov);
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    var first = Stage.OnMap(new Vector3(-10f, 0f, -18f));
                    var second = Stage.OnMap(new Vector3(14f, 0f, 20f));
                    var rest = pov.FromHead(new Vector3(-0.22f, -0.38f, 0.3f));
                    var pointing = pov.FromHead(new Vector3(-0.12f, -0.27f, 0.42f));
                    pov.LeftPosition = Vector3.Lerp(rest, pointing, Cam.Ease(Mathf.Clamp01(c.Time / 0.9f)));
                    pov.LeftAimAt = c.Time < 2.2f ? first : Vector3.Lerp(first, second, Cam.Ease(Mathf.Clamp01((c.Time - 2.2f) / 0.8f)));
                    pov.LeftTrigger = (c.Time > 1.2f && c.Time < 1.35f) || (c.Time > 3.3f && c.Time < 3.45f) ? 1f : 0f;
                }
            };

            yield return new Shot
            {
                Name = "C06_MapMacro", Role = PlayerRole.Commander, Duration = 7f, Warmup = 3f, FieldOfView = 40f, Shake = 0.06f,
                Setup = c => PopulateMap(),
                Tick = c => Cam.Dolly(c, Stage.OnMap(new Vector3(-3f, 0f, 7f)) + Up(0.035f), Stage.OnMap(new Vector3(-1.5f, 0f, 4f)) + Up(0.03f),
                    Stage.OnMap(new Vector3(0f, 0f, 24f)) + Up(0.02f), Stage.OnMap(new Vector3(0f, 0f, 20f)) + Up(0.02f))
            };
        }

        private static UI.UIButton FindButton(string label) =>
            Object.FindObjectsByType<UI.UIButton>().FirstOrDefault(b => b.Label != null && b.Label.text.Contains(label));

        // ---- D: Hand-offs between the two roles -------------------------------------------------

        private static IEnumerable<Shot> Handoffs()
        {
            var pingPoint = new Vector3(6f, 0f, -14f);
            yield return new Shot
            {
                Name = "D01_PingBeacon", Duration = 6f, FieldOfView = 50f, Shake = 0.12f,
                Tick = c =>
                {
                    Cam.Dolly(c, new Vector3(-2f, 1.2f, -4f), new Vector3(-1f, 1.4f, -5.2f), pingPoint + Up(6f), pingPoint + Up(3f));
                    c.At(0.6f, () => Game.Pings.Place(pingPoint));
                    c.At(3.2f, () =>
                    {
                        Visuals.Effects.Burst(Visuals.EffectKind.HolySparkle, pingPoint + Up(1f), 1.2f);
                        Visuals.Effects.Burst(Visuals.EffectKind.Dust, pingPoint, 0.8f);
                        SoundPlayer.PlayField(SoundId.Teleport, pingPoint + Up(1.5f), 1f);
                    });
                }
            };

            Grimgrave.Towers.TowerSite moved = null;
            yield return new Shot
            {
                Name = "D02_TowerArrives", Duration = 6f, FieldOfView = 50f, Shake = 0.1f,
                Setup = c => moved = Stage.Build(0, TowerType.ArcherOutpost),
                Tick = c =>
                {
                    Cam.Dolly(c, new Vector3(4f, 1.6f, -13f), new Vector3(5.5f, 1.9f, -13.5f), new Vector3(10f, 2.6f, -6f), new Vector3(10f, 2.2f, -6f));
                    c.At(0.8f, () => moved.BeginMove());
                    c.At(1.4f, () =>
                    {
                        moved.EndMove(new Vector3(10f, 0f, -6f));
                        c.Jolt = 0.6f;
                    });
                }
            };

            yield return new Shot
            {
                Name = "D03_Construction", Duration = 8f, Warmup = 0.2f, FieldOfView = 45f, Shake = 0.1f,
                Setup = c => Game.Towers.Sites[1].TryOrder(Game.Database.Get(TowerType.ArcherOutpost)),
                Tick = c => Cam.Orbit(c, Game.Towers.Sites[1].Position, 7.5f, 2.4f, -25f, 20f, Up(2.5f))
            };
        }

        // ---- E: Events and the finale -----------------------------------------------------------

        private static IEnumerable<Shot> Events()
        {
            var chest = new Vector3(7f, 0f, -13f);
            yield return new Shot
            {
                Name = "E01_GoldChest", Duration = 6f, FieldOfView = 45f, Shake = 0.1f,
                Setup = c => Stage.StartEvent(FieldEvents.FieldEventKind.GoldChest, chest),
                Tick = c =>
                {
                    Cam.Orbit(c, chest, 3.2f, 1.0f, 150f, 190f, Up(0.5f));
                    c.At(3.5f, () => Object.FindAnyObjectByType<XR.XRRig>().TeleportTo(chest + new Vector3(0.6f, 0f, 0.6f)));
                }
            };

            var grave = new Vector3(-9f, 0f, -15f);
            yield return new Shot
            {
                Name = "E02_CursedTombstone", Duration = 8f, Warmup = 4.2f, FieldOfView = 50f, Shake = 0.15f,
                Setup = c => Stage.StartEvent(FieldEvents.FieldEventKind.Tombstone, grave),
                Tick = c => Cam.Dolly(c, grave + new Vector3(0.5f, 0.6f, 6.5f), grave + new Vector3(0.3f, 0.8f, 4.5f), grave + Up(1.2f), grave + Up(1f))
            };

            yield return new Shot
            {
                Name = "E03_RatSwarm", Duration = 6f, Warmup = 1f, FieldOfView = 45f, Shake = 0.1f,
                Setup = c =>
                {
                    var barrack = Stage.Build(4, TowerType.Barrack);
                    barrack.Health.Reset(400f);
                    Stage.StartEvent(FieldEvents.FieldEventKind.RatAttack, barrack.Position);
                },
                Tick = c => Cam.Orbit(c, Game.Towers.Sites[4].Position, 6.5f, 6f, 190f, 250f, Up(0.3f))
            };

            var idol = new Vector3(-6f, 0f, -10f);
            yield return new Shot
            {
                Name = "E04_MoonstoneDarkness", Duration = 8f, FieldOfView = 50f, Shake = 0.1f,
                Setup = c =>
                {
                    Stage.StartEvent(FieldEvents.FieldEventKind.MoonstoneIdol, idol);
                    Stage.Horde(EnemyType.Shambler, new Vector3(-6f, 0f, -30f), 6, 3f, 400f, 21);
                },
                Tick = c => Cam.Orbit(c, idol, 9f, 2.5f, 160f, 220f, Up(2f))
            };

            yield return new Shot
            {
                Name = "E05_ChapelFalls", Duration = 9f, Warmup = 2.5f, FieldOfView = 50f, Shake = 0.2f,
                Setup = c =>
                {
                    Object.FindAnyObjectByType<XR.XRRig>().TeleportTo(new Vector3(0f, 0f, -28f));
                    for (int i = 0; i < 26; i++)
                    {
                        float angle = i * 360f / 26f * Mathf.Deg2Rad;
                        Stage.Spawn(EnemyType.Shambler, new Vector3(Mathf.Sin(angle), 0f, Mathf.Cos(angle)) * Random.Range(7f, 10f), 1e5f);
                    }
                    for (int i = 0; i < 4; i++) Stage.Spawn(EnemyType.Hollow, new Vector3(5f + i, 0f, 9f), 1e5f);
                    Stage.Spawn(EnemyType.GigaShambler, new Vector3(-6f, 0f, 9f), 1e6f);
                },
                Tick = c =>
                {
                    Cam.Dolly(c, new Vector3(9f, 1.5f, 14f), new Vector3(12f, 6f, 18f), new Vector3(0f, 4f, 0f), new Vector3(0f, 7f, 0f));
                    c.At(4.5f, () =>
                    {
                        var core = Game.Towers.Core;
                        core.Health.Reset(10f);
                        core.TakeDamage(new DamageInfo(1000f, DamageType.True, DamageSource.Enemy, core.Position));
                    });
                    if (c.Time > 4.5f && c.Time < 5.4f) c.Jolt = 1.6f * (5.4f - c.Time);
                }
            };

            yield return new Shot
            {
                Name = "E06_GameOver_POV", FirstPerson = true, Duration = 6f, Warmup = 1.5f, FieldOfView = 75f, Shake = 0f,
                Setup = c =>
                {
                    var pov = c.Pov;
                    pov.HeadPosition = FieldLayout.TrooperSpawn.position + Up(1.65f);
                    pov.HeadRotation = FieldLayout.TrooperSpawn.rotation * Quaternion.Euler(-4f, 0f, 0f);
                    pov.Rig.Head.SetPositionAndRotation(pov.HeadPosition, pov.HeadRotation);
                    pov.LeftPosition = pov.FromHead(new Vector3(-0.25f, -0.45f, 0.25f));
                    pov.RightPosition = pov.FromHead(new Vector3(0.25f, -0.45f, 0.25f));
                    Stage.LongNight(13, 214, 2140, 1124f);
                    var core = Game.Towers.Core;
                    core.Health.Reset(10f);
                    core.TakeDamage(new DamageInfo(1000f, DamageType.True, DamageSource.Enemy, core.Position));
                },
                Tick = c =>
                {
                    var pov = c.Pov;
                    pov.HeadRotation = FieldLayout.TrooperSpawn.rotation * Quaternion.Euler(-4f + Mathf.Sin(c.Time * 0.6f) * 1.5f, Mathf.Sin(c.Time * 0.4f) * 3f, 0f);
                    var rest = pov.FromHead(new Vector3(0.25f, -0.45f, 0.25f));
                    var raised = pov.FromHead(new Vector3(0.16f, -0.28f, 0.4f));
                    pov.RightPosition = Vector3.Lerp(rest, raised, Cam.Ease(Mathf.Clamp01((c.Time - 2f) / 1f)));
                    pov.RightRotation = pov.HeadRotation;
                    var button = FindButton("Rise again");
                    pov.RightAimAt = button != null ? button.transform.position : (Vector3?)null;
                }
            };
        }

        static partial void TowerShots(List<Shot> shots);
        static partial void WeaponShots(List<Shot> shots);

        private static IEnumerable<Shot> TowerGroup()
        {
            var shots = new List<Shot>();
            TowerShots(shots);
            return shots;
        }

        private static IEnumerable<Shot> WeaponGroup()
        {
            var shots = new List<Shot>();
            WeaponShots(shots);
            return shots;
        }
    }
}
