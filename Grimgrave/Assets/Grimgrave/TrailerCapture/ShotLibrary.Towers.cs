using System.Collections.Generic;
using Grimgrave.Core;
using Grimgrave.Enemies;
using UnityEngine;

namespace Grimgrave.Trailer
{
    public static partial class ShotLibrary
    {
        // ---- F: Towers in action ----------------------------------------------------------------

        static partial void TowerShots(List<Shot> shots)
        {
            List<Enemy> horde = null;
            shots.Add(new Shot
            {
                Name = "F01_ArcherVolley", Duration = 7f, Warmup = 3f, FieldOfView = 55f, Shake = 0.12f,
                Setup = c =>
                {
                    Stage.Build(0, TowerType.ArcherOutpost, UpgradePath.A);
                    Stage.Build(4, TowerType.ArcherOutpost);
                    Stage.Build(9, TowerType.ArcherOutpost, UpgradePath.B);
                    horde = Stage.Horde(EnemyType.Shambler, new Vector3(26f, 0f, 6f), 12, 4f, 900f, 31);
                },
                Tick = c =>
                {
                    var tower = Game.Towers.Sites[0].Position;
                    var position = Vector3.Lerp(tower + new Vector3(-7f, 1.1f, -4.5f), tower + new Vector3(-6f, 1.6f, -2.5f), Cam.Ease(c.T));
                    c.LookFrom(position, Vector3.Lerp(tower + Up(3f), Stage.Centroid(horde) + Up(1f), 0.55f));
                }
            });

            shots.Add(new Shot
            {
                Name = "F02_WallHolds", Duration = 8f, Warmup = 8.5f, FieldOfView = 45f, Shake = 0.15f,
                Setup = c =>
                {
                    Stage.Relocate(Stage.Build(0, TowerType.WallOutpost, UpgradePath.B), new Vector3(-5f, 0f, 18f));
                    Stage.Relocate(Stage.Build(1, TowerType.WallOutpost), new Vector3(5f, 0f, 18f));
                    Stage.Horde(EnemyType.Shambler, new Vector3(0f, 0f, 33f), 14, 3.5f, 1e5f, 32);
                },
                Tick = c => Cam.Dolly(c, new Vector3(4f, 3.5f, 11f), new Vector3(-2f, 6f, 12.5f), new Vector3(0f, 1.2f, 21f), new Vector3(0f, 0.8f, 22f))
            });

            shots.Add(new Shot
            {
                Name = "F03_TarThenFire", Duration = 8f, Warmup = 7f, FieldOfView = 45f, Shake = 0.12f, TimeScale = 0.7f,
                Setup = c =>
                {
                    Stage.Relocate(Stage.Build(0, TowerType.TarFlinger, UpgradePath.A), new Vector3(7f, 0f, 15f));
                    Stage.Relocate(Stage.Build(1, TowerType.Scorcher, UpgradePath.A), new Vector3(-3f, 0f, 12f));
                    Stage.Horde(EnemyType.Shambler, new Vector3(0f, 0f, 31f), 12, 3f, 2000f, 33);
                },
                Tick = c => Cam.Dolly(c, new Vector3(9f, 2.3f, 5f), new Vector3(7.5f, 2.6f, 6.5f), new Vector3(0f, 1f, 15f), new Vector3(0f, 1f, 14f))
            });

            shots.Add(new Shot
            {
                Name = "F04_ScorcherBlaze", Duration = 6f, Warmup = 4f, FieldOfView = 50f, Shake = 0.15f,
                Setup = c =>
                {
                    Stage.Build(2, TowerType.Scorcher, UpgradePath.B);
                    Stage.Horde(EnemyType.Shambler, new Vector3(-17f, 0f, 9f), 10, 2.5f, 3000f, 34);
                    Stage.Horde(EnemyType.Spider, new Vector3(-20f, 0f, 2f), 8, 2f, 600f, 35);
                },
                Tick = c => Cam.Orbit(c, Game.Towers.Sites[2].Position, 6.5f, 2.2f, -110f, -60f, Up(1.8f))
            });

            shots.Add(new Shot
            {
                Name = "F05_HolyFountain", Duration = 7f, Warmup = 5f, FieldOfView = 42f, Shake = 0.1f,
                Setup = c =>
                {
                    Stage.Build(1, TowerType.HolyFountain, UpgradePath.B);
                    Stage.Horde(EnemyType.Wraith, new Vector3(4f, 0f, 31f), 8, 3f, 5000f, 36);
                    Stage.Horde(EnemyType.Shambler, new Vector3(-4f, 0f, 30f), 8, 3f, 5000f, 37);
                },
                Tick = c =>
                {
                    float t = Cam.Ease(c.T);
                    var site = Game.Towers.Sites[1].Position;
                    float angle = Mathf.Lerp(-30f, 30f, t) * Mathf.Deg2Rad;
                    var position = site + new Vector3(Mathf.Sin(angle) * 15f, Mathf.Lerp(3f, 7f, t), -Mathf.Cos(angle) * 15f);
                    c.LookFrom(position, site + Up(1.5f) + new Vector3(0f, 0f, 3f));
                }
            });

            shots.Add(new Shot
            {
                Name = "F06_ExecutorPierce", Duration = 7f, Warmup = 1.5f, FieldOfView = 62f, Shake = 0.08f, TimeScale = 0.6f,
                Setup = c =>
                {
                    Stage.Build(0, TowerType.Executor, UpgradePath.B);
                    for (int i = 0; i < 5; i++) Stage.Spawn(EnemyType.Hollow, new Vector3(22f + i * 2f, 0f, 3.4f), 400f);
                },
                Tick = c =>
                {
                    float t = Cam.Ease(c.T);
                    c.LookFrom(new Vector3(Mathf.Lerp(16.5f, 15f, t), 1.3f, -5f), new Vector3(Mathf.Lerp(15.5f, 14.5f, t), 1.6f, 3.4f));
                }
            });

            shots.Add(new Shot
            {
                Name = "F07_MineAndBarrack", Duration = 6f, Warmup = 1f, FieldOfView = 45f, Shake = 0.08f,
                Setup = c =>
                {
                    Stage.Build(3, TowerType.GoldMine, UpgradePath.A);
                    Stage.Build(4, TowerType.Barrack, UpgradePath.B);
                },
                Tick = c => Cam.Dolly(c, new Vector3(-3f, 7f, -21f), new Vector3(2f, 3.5f, -17f), new Vector3(0f, 1f, -9f), new Vector3(2f, 1.5f, -9f))
            });
        }
    }
}
