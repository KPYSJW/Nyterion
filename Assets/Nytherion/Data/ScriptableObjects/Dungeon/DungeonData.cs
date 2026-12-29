// ScriptsArchive/DungeonData.cs

using Nytherion.Data.ScriptableObjects.Enemy;
using Nytherion.GamePlay.Dungeon;
using Nytherion.Core.Enums;
using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Tilemaps;
using UnityEngine.Serialization;

namespace Nytherion.Data.ScriptableObjects.Dungeon
{
    /// <summary>
    /// �̴ϸʿ� ǥ�õ� ���� ������ ������ �����ϴ� ����ü�Դϴ�.
    /// </summary>
    [Serializable]
    public struct MinimapRoomColor
    {
        public RoomFirstDungeonGenerator.RoomType type;
        public Color color;
    }

    /// <summary>
    /// ��ֹ� �����հ� �� ũ��(Ÿ�� ����) ������ ��� Ŭ�����Դϴ�.
    /// </summary>
    [Serializable]
    public class ObstacleData
    {
        [Tooltip("��ֹ��� ���� ���� ������Ʈ �������Դϴ�.")]
        public GameObject prefab;
        [Tooltip("��ֹ��� �����ϴ� ������ ũ�� (Ÿ�� ����)�Դϴ�.")]
        public Vector2Int size = Vector2Int.one;
        [Tooltip("Previous saved prefab names that can be replaced by this definition when loading a map.")]
        public string[] previousPrefabNames;
    }


    /// <summary>
    /// ������ ���� ������ �ʿ��� ��� �������� ��� �ִ� ScriptableObject�Դϴ�.
    /// �� ������ ���� ������ Ư���� �ڵ� ���� ���� �����Ϳ��� ���� ������ �� �ֽ��ϴ�.
    /// </summary>
    [CreateAssetMenu(fileName = "DungeonGenerationData", menuName = "Procedural Generation/Dungeon Generation Data")]
    public class DungeonData : ScriptableObject
    {
        [Header("Stage 4 Final Boss Stage Only")]
        [Tooltip("Use only for Stage 4: Start -> Shop -> Passage -> Boss, with fixed prefab floors and portal links.")]
        public bool isStage4FinalBoss;
        [Tooltip("Material for the outer Stage 4 map border. Leave null to disable.")]
        public Material stage4MapOutlineMaterial;
        [Tooltip("Stage 4's long passage. Author its floor Tilemap around local (0, 0), with an Objects child for fixed decorations.")]
        public GameObject stage4PassagePrefab;
        [Min(4), Tooltip("Empty cells between Stage 4 preset bounds. Does not affect procedural stages.")]
        public int stage4RoomGap = 24;

        [Header("Tile Assets")]
        [Range(1, 2), Tooltip("Visual tiles per logical cell axis. Two keeps the map size while drawing four half-size tiles.")]
        public int tileVisualSubdivisions = 1;
        [Tooltip("Unassigned tiles use the TilemapVisualizer Inspector defaults.")]
        public TileBase floorTile;
        [Tooltip("Tile variants for normal rooms and corridors. If empty, uses Floor Tile.")]
        public TileBase[] floorTileVariants;
        [Tooltip("Optional composed floor treatment for ordinary rooms. Authored special rooms keep their own tiles.")]
        public FloorSurfaceStyle floorSurfaceStyle;
        [Tooltip("Optional grass, cracks, stones and intact dark panels on the subdivided Stage 3 visual grid.")]
        public Stage3FloorStyle stage3FloorStyle;
        public RuleTile wallRuleTile;
        public TileBase portalTile;
        [Tooltip("Optional animated visual per portal entrance. Portal tiles keep their existing collision and travel behavior.")]
        public GameObject portalVisualPrefab;

        [Header("Floor Wear Patches")]
        [Tooltip("Cracked stone tiles placed in clusters. Empty entries are ignored.")]
        public TileBase[] crackedFloorTiles;
        [Tooltip("Stained stone tiles placed in clusters. Cracks take priority where patches overlap.")]
        public TileBase[] stainedFloorTiles;
        [Min(1f)]
        [Tooltip("Approximate size of cracked patches, in cells.")]
        public float crackedFloorPatchSize = 6f;
        [Range(0f, 1f)]
        [Tooltip("Noise cutoff for cracked patches. Higher values cover more floor; this is not an exact percentage.")]
        public float crackedFloorDensity = 0.28f;
        [Min(1f)]
        [Tooltip("Approximate size of stained patches, in cells.")]
        public float stainedFloorPatchSize = 8f;
        [Range(0f, 1f)]
        [Tooltip("Noise cutoff for stained patches. Higher values cover more floor; this is not an exact percentage.")]
        public float stainedFloorDensity = 0.25f;
        [Tooltip("Controls patch placement. Keep this unchanged to reproduce the same wear when loading a saved map.")]
        public int floorWearSeed;

        [Header("Floor Decorations")]
        [Tooltip("Complete decoration patterns to place above ordinary room floors.")]
        public FloorDecorationPattern[] floorDecorations;
        [Range(0f, 1f)]
        [Tooltip("Placement chance per candidate anchor cell. Multi-cell patterns still require their full footprint to be free.")]
        public float floorDecorationChance = 0.025f;
        [Tooltip("Keep this unchanged to reproduce decoration placement when loading the same map.")]
        public int floorDecorationSeed;

        [Header("Special Room Tile Assets")]
        [Tooltip("Start and shop room prefabs take priority over these floor tiles.")]
        public TileBase startRoomTile;
        public TileBase shopRoomTile;
        public TileBase itemRoomTile;
        [Header("Room Settings")]
        [Tooltip("�����ϰ��� �ϴ� ���� �� �����Դϴ�.")]
        public int desiredNumberOfRooms = 15;
        [Tooltip("������ ���� �ּ� ũ�� (����, ���� Ÿ�� ��)�Դϴ�.")]
        public Vector2Int minRoomSize = new Vector2Int(18, 18);
        [Tooltip("������ ���� �ִ� ũ�� (����, ���� Ÿ�� ��)�Դϴ�.")]
        public Vector2Int maxRoomSize = new Vector2Int(22, 22);
        [Tooltip("���� �ܼ��� �簢���� �ƴ�, ���� �簢���� ������ �������� ���·� ������ Ȯ���Դϴ�.")]
        [Range(0, 1)]
        public float compoundRoomChance = 0.7f;
        [Tooltip("Maximum floor width and height after adding branches to normal combat rooms.")]
        [Min(8)] public int maxNormalRoomExtent = 34;

        [Header("Combat Room Interior Terrain")]
        public bool enableRoomInteriorTerrain = true;
        [Range(0f, 1f)] public float roomInteriorTerrainChance = 0.6f;
        [Range(3, 6)] public int minimumInteriorPassageWidth = 4;
        [Tooltip("Zero preserves the existing hole-count distribution; positive values opt into a denser range.")]
        [Range(0, 6)] public int minInteriorFeatures = 0;
        [Range(1, 6)] public int maxInteriorFeatures = 4;
        [Range(0.05f, 0.35f)] public float maxInteriorRemovedFraction = 0.3f;

        [Header("Special Room Settings")]
        [Tooltip("������ ���� ���� �����Դϴ�.")]
        public int numberOfShopRooms = 1;
        [Tooltip("������ ������ ���� �����Դϴ�.")]
        public int numberOfItemRooms = 2;

        [Min(0), Tooltip("수정 방 개수입니다. 기존 특수방 배정 후 남은 일반 방에서 통로 수에 관계없이 무작위로 선택합니다. 0이면 생성하지 않습니다.")]
        public int numberOfCrystalRooms = 0;

        [Header("Statue Trials")]
        [Tooltip("미지정 시 Resources/StatueTrialSettings를 사용합니다.")]
        public StatueTrialSettings statueTrialSettings;

        [Header("Crystal Defense")]
        public Sprite crystalSprite;
        [Min(1f)] public float crystalMaxHealth = 100f;
        [Min(0f)] public float crystalStartCountdown = 3f;
        [Min(1f)] public float crystalDefenseDuration = 30f;
        [Min(0.5f)] public float crystalSpawnInterval = 5f;
        [Min(0.5f), Tooltip("마지막 스폰 이후 추가 보상을 노릴 수 있는 시간입니다.")]
        public float crystalFinalSpawnLeadTime = 5f;
        [Min(1)] public int crystalFirstWaveCount = 2;
        [Min(1)] public int crystalLastWaveCount = 6;
        [Min(0f)] public float crystalPlayerEngageDistance = 2.5f;
        [Range(0f, 1f)] public float crystalBreakPlayerDamageFraction = 0.2f;
        public CurrencyType crystalRewardCurrency = CurrencyType.Gold;
        [Min(0)] public int crystalBaseReward = 30;
        [Min(0)] public int crystalBonusReward = 20;

        [Header("Prefabricated Rooms")]
        [Tooltip("���� ������ ���� Ÿ�ϸ� �������Դϴ�. �������� ������ �Ϲ� ��ó�� �����˴ϴ�.")]
        public GameObject ShopRoomPrefab;
        public GameObject StartRoomPrefab;
        public GameObject ItemRoomPrefab;
        public GameObject bossRoomPrefab;

        [Tooltip("���� �濡 ������ ���� ������ �������Դϴ�.")]
        public EnemyData bossMonsterData;

        [Header("Indestructible Obstacles")]
        [FormerlySerializedAs("obstacles")]
        public ObstacleData[] indestructibleObstacles;
        [Min(0), FormerlySerializedAs("minObstaclesPerRoom")]
        public int minIndestructibleObstaclesPerRoom = 1;
        [Min(0), FormerlySerializedAs("maxObstaclesPerRoom")]
        public int maxIndestructibleObstaclesPerRoom = 2;

        [Header("Destructible Obstacles")]
        public ObstacleData[] destructibleObstacles;
        [Min(0.01f), Tooltip("Scale applied to spawned destructible obstacle visuals and colliders. Shared prefab assets stay unchanged.")]
        public float destructibleObstacleScale = 1f;
        [Min(0)]
        public int minDestructibleObstaclesPerRoom = 2;
        [Min(0)]
        public int maxDestructibleObstaclesPerRoom = 4;

        public IEnumerable<ObstacleData> AllObstacles
        {
            get
            {
                if (indestructibleObstacles != null)
                    foreach (ObstacleData obstacle in indestructibleObstacles)
                        yield return obstacle;
                if (destructibleObstacles != null)
                    foreach (ObstacleData obstacle in destructibleObstacles)
                        yield return obstacle;
            }
        }

        [Header("Minimap Settings")]
        [Tooltip("�����/�̴ϸʿ��� �� �� �������� ǥ�õ� ���� �����Դϴ�.")]
        public MinimapRoomColor[] minimapRoomColors;

        [Header("Monster Settings")]
        [Tooltip("�� �������� ������ �� �ִ� ���� ������ ����Դϴ�.")]
        public List<EnemyData> dungeonMonsters;

        [Range(0f, 1f), Tooltip("일반 전투방과 수정 방의 몬스터별 엘리트 등장 확률입니다.")]
        public float eliteSpawnChance = 0.1f;

        [Tooltip("Minimum monsters per combat room. Set equal to the maximum for a fixed count.")]
        [Min(0)] public int minMonstersPerRoom = 8;

        [Tooltip("Maximum monsters per combat room, inclusive. Does not affect boss spawns.")]
        [Min(0)] public int maxMonstersPerRoom = 12;

        [Header("Wall Settings")]
        [Tooltip("������ ���� �β� (Ÿ�� ����)�Դϴ�.")]
        [Range(0, 10)]
        public int wallThickness = 1;

        [Header("Generation Algorithm Settings")]
        [Tooltip("��� �� ������ ������ �����ϴ� �����Դϴ�. ���� Ŭ���� ����� �ָ� �������ϴ�.")]
        [Range(1f, 2f)]
        public float roomSpacingMultiplier = 1.2f;
        [Tooltip("�� ��ħ�� �ذ��ϱ� ���� ��ġ�� �����ϴ� �˰������� �ݺ� Ƚ���Դϴ�.")]
        public int placementIterations = 50;
        [Tooltip("�䱸 ������ �����ϴ� ���� ���� ������ �������� ��, ��õ��� �ִ� Ƚ���Դϴ�.")]
        public int maxGenerationAttempts = 200;

        [Header("Portal Settings")]
        [Tooltip("���� óġ �� ������ �¸� ��Ż �������Դϴ�.")]
        public GameObject victoryPortalPrefab;
    }
}
