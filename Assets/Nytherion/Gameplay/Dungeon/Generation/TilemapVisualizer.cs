using Nytherion.Data.ScriptableObjects.Dungeon;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;
using UnityEngine.Tilemaps;
using VContainer.Unity;

namespace Nytherion.GamePlay.Dungeon
{
    /// <summary>
    /// 절차적으로 생성된 던전 데이터를 받아 실제 타일맵에 타일을 그리거나 오브젝트를 배치하는 클래스입니다.
    /// </summary>
    public class TilemapVisualizer : MonoBehaviour
    {
        [Header("타일맵 참조")]
        [Tooltip("바닥 타일을 그릴 타일맵")]
        public Tilemap floorTilemap;
        [Tooltip("벽 타일을 그릴 타일맵")]
        public Tilemap wallTilemap;
        [Tooltip("포탈 타일을 그릴 타일맵")]
        public Tilemap portalTilemap;
        [Tooltip("Optional decoration layer. Created automatically above the floor when left unassigned.")]
        public Tilemap decorationTilemap;

        [Header("오브젝트 부모")]
        [Tooltip("생성된 장애물 오브젝트들을 담을 부모 Transform")]
        [SerializeField] private Transform obstacleHolder;

        [Header("타일 에셋")]
        [SerializeField] private TileBase floorTile;
        [SerializeField] private TileBase portalTile;
        [SerializeField] private RuleTile wallRuleTile; // 벽은 RuleTile을 사용하여 자동으로 연결 부위를 처리

        [Header("특수 방 타일 에셋")]
        [SerializeField] private TileBase startRoomTile;
        [SerializeField] private TileBase shopRoomTile;
        [SerializeField] private TileBase itemRoomTile;

        private readonly List<SubdividedDungeonTilemaps.DecorationPlacement> decorationPlacements =
            new List<SubdividedDungeonTilemaps.DecorationPlacement>();
        private HashSet<Vector2Int> stage3SurfaceFloor;
        private HashSet<Vector2Int> stage3SurfaceBlocked;
        private SubdividedDungeonTilemaps subdividedTilemaps;
        private DungeonData activeTileData;
        private FloorAwareWallRuleTile boundWallTile;
        private Tilemap boundWallTilemap;
        private Tilemap createdDecorationTilemap;
        private Transform portalVisualHolder;
        private TilemapRenderer hiddenPortalRenderer;
        private bool portalRendererWasEnabled;
        private PortalTileController visualPortalController;
        private GameObject stage4MapOutline;
        private Mesh stage4MapOutlineMesh;
        private static readonly HashSet<Collider2D> projectilePassThroughWalls = new HashSet<Collider2D>();
        private readonly List<Collider2D> registeredProjectileWalls = new List<Collider2D>();

        public static bool IsProjectilePassThroughWall(Collider2D collider) =>
            collider != null && projectilePassThroughWalls.Contains(collider);

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.SubsystemRegistration)]
        private static void ResetProjectileWalls() => projectilePassThroughWalls.Clear();

        private void RefreshProjectileWalls()
        {
            ClearProjectileWalls();
            if (activeTileData == null || !activeTileData.isStage4FinalBoss || wallTilemap == null) return;
            // Only the transparent boundary tilemap is exempt. Visible obstacle colliders stay unchanged.
            foreach (Collider2D collider in wallTilemap.GetComponents<Collider2D>())
            {
                projectilePassThroughWalls.Add(collider);
                registeredProjectileWalls.Add(collider);
            }
        }

        private void ClearProjectileWalls()
        {
            foreach (Collider2D collider in registeredProjectileWalls) projectilePassThroughWalls.Remove(collider);
            registeredProjectileWalls.Clear();
        }

        private TileBase FloorTile => activeTileData != null && activeTileData.floorTile != null
            ? activeTileData.floorTile : floorTile;
        private RuleTile WallRuleTile => activeTileData != null && activeTileData.wallRuleTile != null
            ? activeTileData.wallRuleTile : wallRuleTile;
        private TileBase PortalTile => activeTileData != null && activeTileData.portalTile != null
            ? activeTileData.portalTile : portalTile;
        private TileBase StartRoomTile => activeTileData != null && activeTileData.startRoomTile != null
            ? activeTileData.startRoomTile : startRoomTile;
        private TileBase ShopRoomTile => activeTileData != null && activeTileData.shopRoomTile != null
            ? activeTileData.shopRoomTile : shopRoomTile;
        private TileBase ItemRoomTile => activeTileData != null && activeTileData.itemRoomTile != null
            ? activeTileData.itemRoomTile : itemRoomTile;

        // Keep Inspector defaults intact so an unassigned tile never inherits a previous stage's override.
        public void ApplyDungeonTiles(DungeonData dungeonData)
        {
            ClearSubdividedTilemaps();
            activeTileData = dungeonData;
            RefreshProjectileWalls();
        }


       

        /// <summary>
        /// 외부(주로 Zenject Installer)에서 타일맵 참조를 설정하기 위한 초기화 메서드입니다.
        /// </summary>
        public void InitializeTilemaps(Tilemap floor, Tilemap wall, Tilemap portal)
        {
            this.floorTilemap = floor;
            this.wallTilemap = wall;
            this.portalTilemap = portal;
            RefreshProjectileWalls();
        }

        public void CreateObjectHolder()
        {
            if(obstacleHolder==null)
            {
                GameObject gameObject=new GameObject("ObjectHolder");
                obstacleHolder=gameObject.transform;
            }
        }

        /// <summary>
        /// 전달받은 장애물 데이터를 기반으로 실제 게임 오브젝트를 생성합니다.
        /// </summary>
        public void InstantiateObstacles(List<RoomFirstDungeonGenerator.PlacedObstacleData> obstaclesToPlace)
        {
            // 기존에 생성된 장애물이 있다면 모두 삭제합니다.
            
           CreateObjectHolder();

            if (obstaclesToPlace == null) return;

            foreach (RoomFirstDungeonGenerator.PlacedObstacleData obstacleData in obstaclesToPlace)
            {
                if (obstacleData.prefab != null)
                {
                    GameObject instance = Instantiate(obstacleData.prefab, obstacleData.worldPosition, Quaternion.identity, obstacleHolder);
                    if (activeTileData != null && activeTileData.destructibleObstacles != null &&
                        activeTileData.destructibleObstacles.Any(definition => definition != null && definition.prefab == obstacleData.prefab))
                    {
                        float multiplier = Mathf.Max(0.01f, activeTileData.destructibleObstacleScale);
                        Vector3 scale = instance.transform.localScale;
                        instance.transform.localScale = new Vector3(scale.x * multiplier, scale.y * multiplier, scale.z);
                    }
                    Nytherion.GamePlay.Rendering.GroundDepthSorting.Attach(instance,
                        instance.GetComponentInChildren<SpriteRenderer>(), rootIsFoot: true);
                }
            }
        }

        public void InstantiateSpecialRoomObjects(
            List<RoomFirstDungeonGenerator.Room> specialRooms,
            DungeonData dungeonData)
        {
            CreateObjectHolder();
            //bool hasDedicatedHolder = specialRoomObjectHolder != null;
           // Transform holder = hasDedicatedHolder ? specialRoomObjectHolder : obstacleHolder;
            if (/*holder == null ||*/ specialRooms == null || dungeonData == null) return;
            
            /*if (hasDedicatedHolder)
            {
                ClearChildren(holder);
            }*/

            foreach (RoomFirstDungeonGenerator.Room room in specialRooms)
            {
                GameObject roomPrefab = GetRoomPrefab(room.type, dungeonData);
                if (roomPrefab == null) continue;

                Transform objectsRoot = roomPrefab.transform.Find("Objects");
                if (objectsRoot == null) continue;

                foreach (Transform child in objectsRoot)
                {
                    if (ShouldSkipRoomObject(child)) continue;

                    Vector3 localPosition = roomPrefab.transform.InverseTransformPoint(child.position);
                    Vector3 worldPosition = (Vector3)room.center + localPosition;
                   GameObject instance = Instantiate(child.gameObject, worldPosition, child.rotation,obstacleHolder);
                    if (child.name == "FloorDetails" && dungeonData.tileVisualSubdivisions > 1)
                        SubdividedDungeonTilemaps.SubdivideDecorationSprites(instance.transform, dungeonData.tileVisualSubdivisions,
                            dungeonData.floorDecorations);

                    var scope = VContainer.Unity.LifetimeScope.Find<GameSceneLifetimeScope>();
                    if (scope != null)
                    {
                        scope.Container.InjectGameObject(instance);
                    }
                }
            }
        }

        /// <summary>
        /// 일반 바닥 타일을 그립니다.
        /// </summary>
        public void PaintFloorTiles(IEnumerable<Vector2Int> floorPositions)
        {
            TileBase[] variants = activeTileData?.floorTileVariants?
                .Where(tile => tile != null)
                .ToArray() ?? new TileBase[0];
            TileBase[] crackedTiles = activeTileData?.crackedFloorTiles?
                .Where(tile => tile != null)
                .ToArray() ?? new TileBase[0];
            TileBase[] stainedTiles = activeTileData?.stainedFloorTiles?
                .Where(tile => tile != null)
                .ToArray() ?? new TileBase[0];
            if (variants.Length == 0 && crackedTiles.Length == 0 && stainedTiles.Length == 0)
            {
                PaintTiles(floorPositions, floorTilemap, FloorTile);
                return;
            }

            if (floorTilemap == null || floorPositions == null) return;

            Vector3Int[] positions = floorPositions.Select(position => (Vector3Int)position).ToArray();
            if (positions.Length == 0) return;

            TileBase[] tiles = new TileBase[positions.Length];
            for (int i = 0; i < positions.Length; i++)
            {
                Vector3Int position = positions[i];
                TileBase tile = variants.Length > 0
                    ? variants[GetFloorVariantIndex(position, variants.Length)]
                    : FloorTile;

                if (crackedTiles.Length > 0 &&
                    GetFloorPatchNoise(position, activeTileData.crackedFloorPatchSize,
                        unchecked((uint)activeTileData.floorWearSeed ^ 0xA511E9B3u)) <
                    Mathf.Clamp01(activeTileData.crackedFloorDensity))
                {
                    tile = crackedTiles[GetFloorVariantIndex(position, crackedTiles.Length)];
                }
                else if (stainedTiles.Length > 0 &&
                    GetFloorPatchNoise(position, activeTileData.stainedFloorPatchSize,
                        unchecked((uint)activeTileData.floorWearSeed ^ 0x63D83595u)) <
                    Mathf.Clamp01(activeTileData.stainedFloorDensity))
                {
                    tile = stainedTiles[GetFloorVariantIndex(position, stainedTiles.Length)];
                }

                tiles[i] = tile;
            }

            floorTilemap.SetTiles(positions, tiles);
        }

        private static int GetFloorVariantIndex(Vector3Int position, int variantCount)
        {
            return (int)(GetFloorHash(position.x, position.y, 0) % (uint)variantCount);
        }

        private static float GetFloorPatchNoise(Vector3Int position, float patchSize, uint seed)
        {
            float sampleX = position.x / Mathf.Max(1f, patchSize);
            float sampleY = position.y / Mathf.Max(1f, patchSize);
            int cellX = Mathf.FloorToInt(sampleX);
            int cellY = Mathf.FloorToInt(sampleY);
            float blendX = Mathf.SmoothStep(0f, 1f, sampleX - cellX);
            float blendY = Mathf.SmoothStep(0f, 1f, sampleY - cellY);
            const float hashScale = 1f / 16777216f;

            // Smooth interpolation makes neighboring cells share a patch, including at negative coordinates.
            float bottomLeft = (GetFloorHash(cellX, cellY, seed) & 0xFFFFFFu) * hashScale;
            float bottomRight = (GetFloorHash(cellX + 1, cellY, seed) & 0xFFFFFFu) * hashScale;
            float topLeft = (GetFloorHash(cellX, cellY + 1, seed) & 0xFFFFFFu) * hashScale;
            float topRight = (GetFloorHash(cellX + 1, cellY + 1, seed) & 0xFFFFFFu) * hashScale;
            return Mathf.Lerp(Mathf.Lerp(bottomLeft, bottomRight, blendX),
                Mathf.Lerp(topLeft, topRight, blendX), blendY);
        }

        private static uint GetFloorHash(int x, int y, uint seed)
        {
            // Mix the cell coordinates so loading a saved layout reproduces the same choices.
            unchecked
            {
                uint hash = (uint)x * 0x9E3779B1u ^ (uint)y * 0x85EBCA77u ^ seed;
                hash ^= hash >> 16;
                hash *= 0x7FEB352Du;
                hash ^= hash >> 15;
                return hash;
            }
        }

        public void PaintFloorDecorations(
            IEnumerable<Vector2Int> floorPositions,
            IEnumerable<Vector2Int> portalPositions,
            List<RoomFirstDungeonGenerator.PlacedObstacleData> obstacles)
        {
            decorationPlacements.Clear();
            stage3SurfaceFloor = null;
            stage3SurfaceBlocked = null;
            if (decorationTilemap != null)
                decorationTilemap.ClearAllTiles();
            if (activeTileData == null || floorTilemap == null || floorPositions == null)
                return;

            if (activeTileData.stage3FloorStyle != null && activeTileData.stage3FloorStyle.IsUsable)
            {
                EnsureDecorationTilemap();
                stage3SurfaceFloor = new HashSet<Vector2Int>(floorPositions);
                stage3SurfaceBlocked = GetDecorationBlockedCells(portalPositions, obstacles);
                return;
            }

            if (activeTileData.floorSurfaceStyle != null && activeTileData.floorSurfaceStyle.IsUsable)
            {
                PaintStyledFloor(new HashSet<Vector2Int>(floorPositions), portalPositions, obstacles);
                return;
            }

            FloorDecorationPattern[] patterns = activeTileData.floorDecorations?
                .Where(pattern => pattern != null && pattern.IsComplete)
                .ToArray();
            float chance = Mathf.Clamp01(activeTileData.floorDecorationChance);
            if (patterns == null || patterns.Length == 0 || chance <= 0f)
                return;

            EnsureDecorationTilemap();
            HashSet<TileBase> baseTiles = new HashSet<TileBase>(
                activeTileData.floorTileVariants?.Where(tile => tile != null) ?? Enumerable.Empty<TileBase>());
            if (FloorTile != null)
                baseTiles.Add(FloorTile);

            baseTiles.ExceptWith(activeTileData.crackedFloorTiles ?? new TileBase[0]);
            baseTiles.ExceptWith(activeTileData.stainedFloorTiles ?? new TileBase[0]);
            HashSet<Vector2Int> available = new HashSet<Vector2Int>(
                floorPositions.Where(cell => baseTiles.Contains(floorTilemap.GetTile((Vector3Int)cell))));
            available.ExceptWith(GetDecorationBlockedCells(portalPositions, obstacles));

            uint seed = unchecked((uint)activeTileData.floorDecorationSeed);
            // A fixed priority and tie-break order reproduces placement independently of HashSet enumeration.
            Vector2Int[] anchors = available
                .OrderBy(cell => GetFloorHash(cell.x, cell.y, seed))
                .ThenBy(cell => cell.x)
                .ThenBy(cell => cell.y)
                .ToArray();
            foreach (Vector2Int anchor in anchors)
            {
                float roll = (GetFloorHash(anchor.x, anchor.y, seed ^ 0xB5297A4Du) & 0xFFFFFFu) / 16777216f;
                if (!available.Contains(anchor) || roll >= chance)
                    continue;

                int firstPattern = (int)(GetFloorHash(anchor.x, anchor.y, seed ^ 0x68E31DA4u) % (uint)patterns.Length);
                for (int attempt = 0; attempt < patterns.Length; attempt++)
                {
                    FloorDecorationPattern pattern = patterns[(firstPattern + attempt) % patterns.Length];
                    if (TryPlaceDecoration(pattern, anchor, available))
                        break;
                }
            }
        }

        private void PaintStyledFloor(HashSet<Vector2Int> floor, IEnumerable<Vector2Int> portals,
            List<RoomFirstDungeonGenerator.PlacedObstacleData> obstacles)
        {
            FloorSurfaceStyle style = activeTileData.floorSurfaceStyle;
            var baseTiles = style.baseTiles.Where(tile => tile != null).ToArray();
            var inlays = style.inlayTiles?.Where(tile => tile != null).ToArray() ?? new TileBase[0];
            var debris = style.debrisTiles?.Where(tile => tile != null).ToArray() ?? new TileBase[0];
            var blocked = GetDecorationBlockedCells(portals, obstacles);
            var plan = FloorSurfaceLayout.Build(floor, blocked, style.seed, style.debrisDensity);
            bool slabs = style.slabTiles != null && style.slabTiles.Length == 16 && style.slabTiles.All(tile => tile != null);
            bool cobbles = style.cobbleTiles != null && style.cobbleTiles.Length == 4 && style.cobbleTiles.All(tile => tile != null);
            EnsureDecorationTilemap();
            foreach (var cell in floor)
            {
                uint hash = FloorSurfaceLayout.Hash(cell.x, cell.y, (uint)style.seed);
                float wear = GetFloorPatchNoise((Vector3Int)cell, 3.5f, (uint)style.seed ^ 0xD1B54A35u);
                TileBase tile = wear < 0.42f ? baseTiles[hash % (uint)baseTiles.Length] : baseTiles[0];
                float material = GetFloorPatchNoise((Vector3Int)cell, 8f, (uint)style.seed ^ 0x94D049BBu);
                Color tint = Color.white;
                if (plan.wallDistances[cell] > 1 && slabs && material < 0.3f)
                {
                    tile = style.slabTiles[PositiveRemainder(cell.y, 4) * 4 + PositiveRemainder(cell.x, 4)];
                    tint = style.materialTint;
                }
                else if (plan.wallDistances[cell] > 1 && cobbles && material > 0.68f)
                {
                    tile = style.cobbleTiles[PositiveRemainder(cell.y, 2) * 2 + PositiveRemainder(cell.x, 2)];
                    tint = style.materialTint;
                }
                floorTilemap.SetTile((Vector3Int)cell, tile);
                // Wear sprites carry the same background as the quiet floor. Keep their tint
                // identical so a tile boundary does not become a visible square around a mark.
                TintFloorCell(cell, tint);
            }
            if (style.pavingTiles != null && style.pavingTiles.Length == 9 && style.pavingTiles.All(tile => tile != null))
            {
                foreach (var panel in plan.panels)
                {
                    TileBase[] panelTiles = style.pavingTiles;
                    Color panelTint = style.pavingTint;
                    int kind = plan.panelKinds.TryGetValue(new Vector2Int(panel.xMin, panel.yMin), out int plannedKind)
                        ? plannedKind : FloorSurfaceLayout.PanelKind(panel, style.seed);
                    TileBase[] candidate = kind == 1 || kind == 4 || kind == 5 ? style.ornatePavingTiles : kind == 2 ? style.redCarpetTiles :
                        kind == 3 ? style.blueCarpetTiles : null;
                    if (candidate != null && candidate.Length == 9 && candidate.All(tile => tile != null))
                    {
                        panelTiles = candidate;
                        panelTint = kind == 4 || kind == 5 ? style.mosaicTint : kind == 1 ? style.ornatePavingTint :
                            kind == 2 ? style.redCarpetTint : style.blueCarpetTint;
                    }
                    for (int y = panel.yMin; y < panel.yMax; y++)
                    for (int x = panel.xMin; x < panel.xMax; x++)
                    {
                        int column = x == panel.xMin ? 0 : x == panel.xMax - 1 ? 2 : 1;
                        int row = y == panel.yMin ? 0 : y == panel.yMax - 1 ? 2 : 1;
                        var cell = new Vector2Int(x, y);
                        PaintSurfaceDetail(cell, panelTiles[row * 3 + column], panelTint);
                    }
                    if (kind == 4 || kind == 5) PaintPatternedInlay(panel, kind, style);
                    if (inlays.Length > 0 && panelTiles == style.pavingTiles)
                    {
                        var center = new Vector2Int(panel.xMin + panel.width / 2, panel.yMin + panel.height / 2);
                        int index = (int)(FloorSurfaceLayout.Hash(center.x, center.y, (uint)style.seed) % (uint)inlays.Length);
                        PaintSurfaceDetail(center, inlays[index], style.inlayTint);
                    }
                    else if (panelTiles == candidate && (kind == 2 || kind == 3))
                    {
                        var emblems = (kind == 2 ? style.redCarpetEmblems : style.blueCarpetEmblems)?
                            .Where(tile => tile != null).ToArray() ?? new TileBase[0];
                        if (emblems.Length > 0)
                        {
                            var center = new Vector2Int(panel.xMin + panel.width / 2, panel.yMin + panel.height / 2);
                            int index = (int)(FloorSurfaceLayout.Hash(center.x, center.y, (uint)style.seed) % (uint)emblems.Length);
                            PaintSurfaceDetail(center, emblems[index], panelTint);
                        }
                    }
                }
            }
            if (debris.Length > 0)
                foreach (var cell in plan.debris)
                {
                    int index = (int)(FloorSurfaceLayout.Hash(cell.x, cell.y, (uint)style.seed) % (uint)debris.Length);
                    PaintSurfaceDetail(cell, debris[index], style.debrisTint);
                }
        }

        private static int PositiveRemainder(int value, int divisor) => (value % divisor + divisor) % divisor;

        private void PaintPatternedInlay(RectInt panel, int kind, FloorSurfaceStyle style)
        {
            TileBase[] center = kind == 4 ? style.mosaicCenterTiles : style.diamondTiles;
            if (center == null || center.Length != 4 || center.Any(tile => tile == null)) return;
            var rosettes = style.mosaicRosetteTiles?.Where(tile => tile != null).ToArray() ?? new TileBase[0];
            int centerX = panel.xMin + (panel.width - 2) / 2;
            int centerY = panel.yMin + (panel.height - 2) / 2;
            for (int y = panel.yMin + 1; y < panel.yMax - 1; y++)
            for (int x = panel.xMin + 1; x < panel.xMax - 1; x++)
            {
                TileBase tile;
                if (kind == 5)
                    tile = center[PositiveRemainder(y - panel.yMin - 1, 2) * 2 + PositiveRemainder(x - panel.xMin - 1, 2)];
                else if (x >= centerX && x < centerX + 2 && y >= centerY && y < centerY + 2)
                    tile = center[(y - centerY) * 2 + x - centerX];
                else if (rosettes.Length > 0)
                    tile = rosettes[(int)(FloorSurfaceLayout.Hash(x, y, (uint)style.seed) % (uint)rosettes.Length)];
                else continue;
                PaintSurfaceDetail(new Vector2Int(x, y), tile, style.mosaicTint);
            }
        }

        private void TintFloorCell(Vector2Int cell, Color color)
        {
            floorTilemap.RemoveTileFlags((Vector3Int)cell, TileFlags.LockColor);
            floorTilemap.SetColor((Vector3Int)cell, color);
        }

        public void PaintWaterPools(IEnumerable<HashSet<Vector2Int>> rooms)
        {
            FloorSurfaceStyle style = activeTileData?.floorSurfaceStyle;
            if (wallTilemap == null || style == null || style.waterPoolChance <= 0f || style.waterTiles == null ||
                style.waterTiles.Length != 9 || style.waterTiles.Any(tile => tile == null)) return;
            // A translucent overlay alone cannot block movement: the pool is painted onto the
            // existing Wall layer with full Grid collider tiles and the wall's Not Walkable modifier.
            if (style.waterTiles.Any(tile => !(tile is Tile gridTile) || gridTile.colliderType != Tile.ColliderType.Grid))
            {
                Debug.LogError("[Floor Water] Pool tiles require Grid colliders.");
                return;
            }
            var water = FloorWaterLayout.SelectPools(rooms, style.seed, style.waterPoolChance);
            foreach (var cell in water)
            {
                int column = !water.Contains(cell + Vector2Int.left) ? 0 : !water.Contains(cell + Vector2Int.right) ? 2 : 1;
                int row = !water.Contains(cell + Vector2Int.down) ? 0 : !water.Contains(cell + Vector2Int.up) ? 2 : 1;
                wallTilemap.SetTile((Vector3Int)cell, style.waterTiles[row * 3 + column]);
            }
            var collider = wallTilemap.GetComponent<TilemapCollider2D>();
            if (collider != null && collider.hasTilemapChanges) collider.ProcessTilemapChanges();
        }

        private void PaintSurfaceDetail(Vector2Int cell, TileBase tile, Color tint)
        {
            Vector3Int target = decorationTilemap.WorldToCell(floorTilemap.GetCellCenterWorld((Vector3Int)cell));
            decorationTilemap.SetTile(target, tile);
            decorationTilemap.RemoveTileFlags(target, TileFlags.LockColor);
            decorationTilemap.SetColor(target, tint);
        }

        private void EnsureDecorationTilemap()
        {
            if (decorationTilemap == null)
            {
                GameObject layer = new GameObject("FloorDecorationTilemap", typeof(Tilemap), typeof(TilemapRenderer));
                layer.layer = floorTilemap.gameObject.layer;
                createdDecorationTilemap = layer.GetComponent<Tilemap>();
                decorationTilemap = createdDecorationTilemap;
            }

            if (decorationTilemap == createdDecorationTilemap)
            {
                Transform floorTransform = floorTilemap.transform;
                decorationTilemap.transform.SetParent(floorTransform.parent, false);
                decorationTilemap.transform.localPosition = floorTransform.localPosition;
                decorationTilemap.transform.localRotation = floorTransform.localRotation;
                decorationTilemap.transform.localScale = floorTransform.localScale;
                decorationTilemap.tileAnchor = floorTilemap.tileAnchor;
                decorationTilemap.orientation = floorTilemap.orientation;
                decorationTilemap.orientationMatrix = floorTilemap.orientationMatrix;
            }

            TilemapRenderer floorRenderer = floorTilemap.GetComponent<TilemapRenderer>();
            TilemapRenderer decorationRenderer = decorationTilemap.GetComponent<TilemapRenderer>();
            if (floorRenderer != null && decorationRenderer != null)
            {
                decorationRenderer.sharedMaterials = floorRenderer.sharedMaterials;
                decorationRenderer.sortingLayerID = floorRenderer.sortingLayerID;
                decorationRenderer.sortingOrder = floorRenderer.sortingOrder + 1;
                decorationRenderer.sortOrder = floorRenderer.sortOrder;
            }
        }

        private HashSet<Vector2Int> GetDecorationBlockedCells(
            IEnumerable<Vector2Int> portalPositions,
            List<RoomFirstDungeonGenerator.PlacedObstacleData> obstacles)
        {
            HashSet<Vector2Int> blocked = new HashSet<Vector2Int>();
            if (portalPositions != null)
            {
                foreach (Vector2Int portal in portalPositions)
                {
                    for (int x = -1; x <= 1; x++)
                        for (int y = -1; y <= 1; y++)
                            blocked.Add(portal + new Vector2Int(x, y));
                }
            }

            if (obstacles == null) return blocked;
            foreach (RoomFirstDungeonGenerator.PlacedObstacleData obstacle in obstacles)
            {
                Vector2Int center = (Vector2Int)floorTilemap.WorldToCell(obstacle.worldPosition);
                Vector2Int size = Vector2Int.one;
                // Stored obstacle placements identify a prefab, so reserve the largest configured footprint for it.
                if (activeTileData != null)
                {
                    foreach (ObstacleData definition in activeTileData.AllObstacles)
                    {
                        if (definition != null && definition.prefab == obstacle.prefab)
                            size = Vector2Int.Max(size, definition.size);
                    }
                }

                int marginX = Mathf.CeilToInt((size.x - 1) / 2f);
                int marginY = Mathf.CeilToInt((size.y - 1) / 2f);
                for (int x = -marginX; x <= marginX; x++)
                    for (int y = -marginY; y <= marginY; y++)
                        blocked.Add(center + new Vector2Int(x, y));
            }

            return blocked;
        }

        private bool TryPlaceDecoration(
            FloorDecorationPattern pattern, Vector2Int anchor, HashSet<Vector2Int> available)
        {
            Vector3Int[] positions = new Vector3Int[pattern.tiles.Length];
            for (int y = 0; y < pattern.size.y; y++)
            {
                for (int x = 0; x < pattern.size.x; x++)
                {
                    Vector2Int cell = anchor + new Vector2Int(x, y);
                    if (!available.Contains(cell))
                        return false;

                    Vector3 worldCenter = floorTilemap.GetCellCenterWorld((Vector3Int)cell);
                    positions[y * pattern.size.x + x] = decorationTilemap.WorldToCell(worldCenter);
                }
            }

            decorationTilemap.SetTiles(positions, pattern.tiles);
            decorationPlacements.Add(new SubdividedDungeonTilemaps.DecorationPlacement(positions[0], pattern));
            for (int y = 0; y < pattern.size.y; y++)
                for (int x = 0; x < pattern.size.x; x++)
                    available.Remove(anchor + new Vector2Int(x, y));

            return true;
        }

        /// <summary>
        /// RuleTile을 사용하여 벽 타일을 그립니다.
        /// </summary>
        public void PaintWallsWithRuleTile(IEnumerable<Vector2Int> wallPositions)
        {
            RefreshProjectileWalls();
            ReleaseWallTileBinding();
            RuleTile tile = WallRuleTile;
            if (tile is FloorAwareWallRuleTile floorAwareTile && wallTilemap != null && floorTilemap != null)
            {
                boundWallTile = floorAwareTile;
                boundWallTilemap = wallTilemap;
                floorAwareTile.BindFloorTilemap(wallTilemap, floorTilemap);
            }

            PaintTiles(wallPositions, wallTilemap, tile);
            Debug.Log("타일완성");
        }

        private void ReleaseWallTileBinding()
        {
            if (boundWallTile != null)
                boundWallTile.UnbindFloorTilemap(boundWallTilemap);

            boundWallTile = null;
            boundWallTilemap = null;
        }

        public void RebuildSubdividedTilemaps()
        {
            ClearSubdividedTilemaps();
            int subdivisions = activeTileData != null ? activeTileData.tileVisualSubdivisions : 1;
            if (subdivisions <= 1 || floorTilemap == null || wallTilemap == null) return;
            subdividedTilemaps = new SubdividedDungeonTilemaps();
            subdividedTilemaps.Build(floorTilemap, wallTilemap, WallRuleTile, subdivisions,
                decorationTilemap, decorationPlacements, activeTileData.stage3FloorStyle,
                stage3SurfaceFloor, stage3SurfaceBlocked);
        }

        private void ClearSubdividedTilemaps()
        {
            subdividedTilemaps?.Dispose();
            subdividedTilemaps = null;
        }

        private void OnDestroy()
        {
            ClearSubdividedTilemaps();
            ClearProjectileWalls();
            ClearStage4MapOutline();
            ClearPortalVisuals();
            ReleaseWallTileBinding();
            if (createdDecorationTilemap != null)
            {
                if (Application.isPlaying)
                    Destroy(createdDecorationTilemap.gameObject);
                else
                    DestroyImmediate(createdDecorationTilemap.gameObject);
            }
        }

        /// <summary>
        /// 포탈 타일을 그립니다.
        /// </summary>
        public void PaintPortals(IEnumerable<Vector2Int> portalPositions)
        {
            ClearPortalVisuals();
            HashSet<Vector2Int> cells = portalPositions != null
                ? new HashSet<Vector2Int>(portalPositions)
                : new HashSet<Vector2Int>();
            PaintTiles(cells, portalTilemap, PortalTile);

            GameObject visualPrefab = activeTileData != null ? activeTileData.portalVisualPrefab : null;
            if (visualPrefab == null || portalTilemap == null || PortalTile == null || cells.Count == 0)
                return;

            visualPortalController = portalTilemap.GetComponent<PortalTileController>();
            if (visualPortalController != null) visualPortalController.BeginVisualEntrances();

            // Hide only the tile graphics; the Tilemap and its collision remain unchanged.
            hiddenPortalRenderer = portalTilemap.GetComponent<TilemapRenderer>();
            if (hiddenPortalRenderer != null)
            {
                portalRendererWasEnabled = hiddenPortalRenderer.enabled;
                hiddenPortalRenderer.enabled = false;
            }

            CreateObjectHolder();
            portalVisualHolder = new GameObject("PortalVisuals").transform;
            portalVisualHolder.SetParent(obstacleHolder, false);
            Vector2Int[] directions = { Vector2Int.up, Vector2Int.down, Vector2Int.left, Vector2Int.right };
            var queue = new Queue<Vector2Int>();
            int entranceIndex = 0;

            // Each entrance gets one visual; Stage 4 centers it on the floor strip instead of tile centers.
            while (cells.Count > 0)
            {
                Vector2Int first = cells.OrderBy(cell => cell.x).ThenBy(cell => cell.y).First();
                cells.Remove(first);
                queue.Enqueue(first);
                var entranceCells = new List<Vector2Int>();
                while (queue.Count > 0)
                {
                    Vector2Int cell = queue.Dequeue();
                    entranceCells.Add(cell);
                    foreach (Vector2Int direction in directions)
                    {
                        Vector2Int neighbor = cell + direction;
                        if (cells.Remove(neighbor)) queue.Enqueue(neighbor);
                    }
                }

                if (!TryGetPortalFloorAnchor(entranceCells, visualPrefab, out Vector3 floorAnchor))
                {
                    Debug.LogWarning("Portal visual skipped: its image and activation area do not fit on the floor.", this);
                    continue;
                }
                GameObject visual = Instantiate(visualPrefab, floorAnchor, Quaternion.identity, portalVisualHolder);
                visual.name = visualPrefab.name + "_" + entranceIndex++;
                if (visualPortalController != null)
                {
                    Vector2Int centerCell = entranceCells.OrderBy(cell => cell.x)
                        .ThenBy(cell => cell.y).ElementAt(entranceCells.Count / 2);
                    visualPortalController.RegisterVisualEntrance((Vector3Int)centerCell, floorAnchor, visual);
                }
            }
        }

        private bool TryGetPortalFloorAnchor(List<Vector2Int> entranceCells, GameObject visualPrefab, out Vector3 anchor)
        {
            anchor = Vector3.zero;
            if (floorTilemap == null || portalTilemap == null || visualPrefab == null || entranceCells.Count == 0)
                return false;

            SpriteRenderer image = visualPrefab.GetComponentInChildren<SpriteRenderer>(true);
            if (image == null || image.sprite == null) return false;
            Vector3 imageSize = image.sprite.bounds.size;
            Vector3 imageScale = image.transform.lossyScale;
            float radius = visualPortalController != null ? visualPortalController.CenterActivationRadius : 0.3f;
            Vector2 halfSize = new Vector2(
                Mathf.Max(Mathf.Abs(imageSize.x * imageScale.x) * 0.5f, radius),
                Mathf.Max(Mathf.Abs(imageSize.y * imageScale.y) * 0.5f, radius));

            int width = entranceCells.Max(cell => cell.x) - entranceCells.Min(cell => cell.x);
            int height = entranceCells.Max(cell => cell.y) - entranceCells.Min(cell => cell.y);
            Vector2Int[] inwardDirections = width >= height
                ? new[] { Vector2Int.down, Vector2Int.up }
                : new[] { Vector2Int.right, Vector2Int.left };

            // Check the closest strip first, keeping the visual centered along the doorway.
            int searchDepth = Mathf.Max(3, Mathf.CeilToInt(Mathf.Max(halfSize.x, halfSize.y)) + 2);
            for (int distance = 1; distance <= searchDepth; distance++)
            foreach (Vector2Int direction in inwardDirections)
            {
                Vector3 sum = Vector3.zero;
                bool allOnFloor = true;
                foreach (Vector2Int entranceCell in entranceCells)
                {
                    Vector3 worldCenter = portalTilemap.GetCellCenterWorld(
                        (Vector3Int)(entranceCell + direction * distance));
                    Vector3Int floorCell = floorTilemap.WorldToCell(worldCenter);
                    if (!floorTilemap.HasTile(floorCell))
                    {
                        allOnFloor = false;
                        break;
                    }
                    sum += floorTilemap.GetCellCenterWorld(floorCell);
                }
                if (!allOnFloor) continue;

                Vector3 center = sum / entranceCells.Count;
                if (activeTileData != null && activeTileData.isStage4FinalBoss)
                    center = CenterStage4PortalOnFloorStrip(center, direction);
                if (!IsPortalFootprintOnFloor(center, halfSize)) continue;
                anchor = center;
                return true;
            }
            return false;
        }

        private Vector3 CenterStage4PortalOnFloorStrip(Vector3 center, Vector2Int inwardDirection)
        {
            Vector3Int cell = floorTilemap.WorldToCell(center);
            Vector3Int axis = inwardDirection.y != 0 ? Vector3Int.right : Vector3Int.up;
            Vector3Int[] strip = FindPortalFloorStrip(cell, axis, floorTilemap.HasTile);
            // Average the two edge-cell centers: even-width entrances can center between tiles.
            Vector3 midpoint = (floorTilemap.GetCellCenterWorld(strip[0]) +
                floorTilemap.GetCellCenterWorld(strip[1])) * 0.5f;
            Vector3 tangent = (floorTilemap.CellToWorld(cell + axis) - floorTilemap.CellToWorld(cell)).normalized;
            return center + tangent * Vector3.Dot(midpoint - center, tangent);
        }

        private static Vector3Int[] FindPortalFloorStrip(Vector3Int cell, Vector3Int axis,
            System.Func<Vector3Int, bool> hasFloor)
        {
            Vector3Int first = cell;
            Vector3Int last = cell;
            while (hasFloor(first - axis)) first -= axis;
            while (hasFloor(last + axis)) last += axis;
            return new[] { first, last };
        }

        private bool IsPortalFootprintOnFloor(Vector3 center, Vector2 halfSize)
        {
            // Inset only the exact outer edges so tiles touching at a border are not counted twice.
            const float inset = 0.001f;
            Vector3Int min = floorTilemap.WorldToCell(center - new Vector3(halfSize.x - inset, halfSize.y - inset, 0f));
            Vector3Int max = floorTilemap.WorldToCell(center + new Vector3(halfSize.x - inset, halfSize.y - inset, 0f));
            for (int y = min.y; y <= max.y; y++)
            for (int x = min.x; x <= max.x; x++)
                if (!floorTilemap.HasTile(new Vector3Int(x, y, min.z))) return false;
            return true;
        }

        private void ClearPortalVisuals()
        {
            if (visualPortalController != null)
            {
                visualPortalController.ClearVisualEntrances();
                visualPortalController = null;
            }
            if (portalVisualHolder != null)
            {
                portalVisualHolder.gameObject.SetActive(false);
                if (Application.isPlaying) Destroy(portalVisualHolder.gameObject);
                else DestroyImmediate(portalVisualHolder.gameObject);
                portalVisualHolder = null;
            }
            if (hiddenPortalRenderer != null)
            {
                hiddenPortalRenderer.enabled = portalRendererWasEnabled;
                hiddenPortalRenderer = null;
            }
        }

        /// <summary>
        /// 시작 방, 상점 방 등 특수 방의 바닥을 종류에 맞는 타일로 그립니다.
        /// </summary>
        public void PaintSpecialRoomFloors(
            List<RoomFirstDungeonGenerator.Room> specialRooms,
            DungeonData dungeonData,
            Dictionary<RoomFirstDungeonGenerator.Room, HashSet<Vector2Int>> roomFloorData)
        {
            foreach (RoomFirstDungeonGenerator.Room room in specialRooms)
            {
                if (dungeonData.isStage4FinalBoss)
                {
                    GameObject preset = GetRoomPrefab(room.type, dungeonData);
                    if (preset != null)
                        PaintPrefab(room.center, preset.GetComponentInChildren<Tilemap>());
                    continue;
                }

                // 보스 방이고, 프리팹이 지정되어 있다면 프리팹을 그립니다.
                if (room.type == RoomFirstDungeonGenerator.RoomType.Boss && dungeonData.bossRoomPrefab != null)
                {
                    PaintPrefab(room.center, dungeonData.bossRoomPrefab.GetComponentInChildren<Tilemap>());
                }
                else if (room.type == RoomFirstDungeonGenerator.RoomType.Shop && dungeonData.ShopRoomPrefab != null)
                {
                    PaintPrefab(room.center, dungeonData.ShopRoomPrefab.GetComponentInChildren<Tilemap>());
                }
                else if (room.type == RoomFirstDungeonGenerator.RoomType.Start && dungeonData.StartRoomPrefab != null)
                {
                    PaintPrefab(room.center, dungeonData.StartRoomPrefab.GetComponentInChildren<Tilemap>());
                }
                else // 그 외의 특수 방
                {
                    TileBase tileToUse = GetTileForRoomType(room.type);
                    if (tileToUse != null && roomFloorData.TryGetValue(room, out HashSet<Vector2Int> floorPositions))
                    {
                        PaintTiles(floorPositions, floorTilemap, tileToUse);
                    }
                }
            }
        }

        /// <summary>
        /// 모든 타일맵과 생성된 오브젝트를 지웁니다.
        /// </summary>
        public void Clear()
        {
            ClearSubdividedTilemaps();
            decorationPlacements.Clear();
            stage3SurfaceFloor = null;
            stage3SurfaceBlocked = null;
            ClearProjectileWalls();
            ClearStage4MapOutline();
            ClearPortalVisuals();
            floorTilemap?.ClearAllTiles();
            wallTilemap?.ClearAllTiles();
            portalTilemap?.ClearAllTiles();
            if (decorationTilemap != null)
                decorationTilemap.ClearAllTiles();
            ReleaseWallTileBinding();

            // 장애물 홀더의 자식 오브젝트들도 모두 삭제합니다.
             CreateObjectHolder();
            if (obstacleHolder != null)
            {
                ClearChildren(obstacleHolder);
            }

            
        }

        /// <summary>
        /// 여러 개의 타일을 한 번에 그리는 최적화된 메서드입니다.
        /// SetTile을 반복 호출하는 것보다 SetTiles를 한 번 호출하는 것이 훨씬 빠릅니다.
        /// </summary>
        public void PaintTiles(IEnumerable<Vector2Int> positions, Tilemap tilemap, TileBase tile)
        {
            if (tile == null || tilemap == null || positions == null || !positions.Any()) return;

            // 1. Vector2Int 컬렉션을 Vector3Int 배열로 변환합니다.
            Vector3Int[] positionArray = positions.Select(pos => (Vector3Int)pos).ToArray();
            // 2. 타일 배열을 생성합니다.
            TileBase[] tileArray = Enumerable.Repeat(tile, positionArray.Length).ToArray();
            // 3. SetTiles 메서드로 한 번에 그립니다.
            tilemap.SetTiles(positionArray, tileArray);
        }

        /// <summary>
        /// 방 종류에 맞는 타일 에셋을 반환합니다.
        /// </summary>
        public TileBase GetTileForRoomType(RoomFirstDungeonGenerator.RoomType type)
        {
            if (activeTileData != null)
            {
                TileBase roomTile = null;
                switch (type)
                {
                    case RoomFirstDungeonGenerator.RoomType.Start:
                        roomTile = activeTileData.startRoomTile;
                        break;
                    case RoomFirstDungeonGenerator.RoomType.Shop:
                        roomTile = activeTileData.shopRoomTile;
                        break;
                    case RoomFirstDungeonGenerator.RoomType.Item:
                        roomTile = activeTileData.itemRoomTile;
                        break;
                }
                if (roomTile != null) return roomTile;

                // A prefab's main floor matches its room better than Inspector defaults.
                TileBase prefabFloor = GetMainPrefabFloorTile(GetRoomPrefab(type, activeTileData));
                if (prefabFloor != null) return prefabFloor;
                if (activeTileData.floorTile != null) return activeTileData.floorTile;
                return activeTileData.floorTileVariants?.FirstOrDefault(tile => tile != null);
            }

            // Preserve the legacy Inspector setup when no dungeon data is bound.
            switch (type)
            {
                case RoomFirstDungeonGenerator.RoomType.Start:
                    return StartRoomTile;
                case RoomFirstDungeonGenerator.RoomType.Shop:
                    return ShopRoomTile;
                case RoomFirstDungeonGenerator.RoomType.Item:
                    return ItemRoomTile;
                default:
                    return FloorTile;
            }
        }

        private static TileBase GetMainPrefabFloorTile(GameObject prefab)
        {
            Tilemap tilemap = prefab != null ? prefab.GetComponentInChildren<Tilemap>() : null;
            if (tilemap == null) return null;

            Dictionary<TileBase, int> counts = new Dictionary<TileBase, int>();
            TileBase mainTile = null;
            int mainCount = 0;
            foreach (Vector3Int cell in tilemap.cellBounds.allPositionsWithin)
            {
                TileBase tile = tilemap.GetTile(cell);
                if (tile == null) continue;
                counts.TryGetValue(tile, out int count);
                count++;
                counts[tile] = count;
                if (count > mainCount)
                {
                    mainCount = count;
                    mainTile = tile;
                }
            }
            return mainTile;
        }

        /// <summary>
        /// 지정된 Tilemap 프리팹을 특정 위치에 그립니다.
        /// </summary>
        public void RebuildStage4MapOutline()
        {
            ClearStage4MapOutline();
            if (activeTileData == null || !activeTileData.isStage4FinalBoss || floorTilemap == null ||
                activeTileData.stage4MapOutlineMaterial == null) return;

            var occupied = new HashSet<Vector2Int>();
            Sprite referenceSprite = null;
            foreach (Vector3Int cell in floorTilemap.cellBounds.allPositionsWithin)
            {
                Sprite sprite = floorTilemap.GetSprite(cell);
                if (sprite == null || floorTilemap.GetColor(cell).a <= 0f) continue;
                occupied.Add(new Vector2Int(cell.x, cell.y));
                if (referenceSprite == null) referenceSprite = sprite;
            }
            if (occupied.Count == 0) return;

            HashSet<Vector2Int> exterior = FindStage4ExteriorCells(occupied);
            var vertices = new List<Vector3>();
            var triangles = new List<int>();
            float pixelWidth = 1f / Mathf.Max(1f, referenceSprite.pixelsPerUnit);
            foreach (Vector2Int cell in occupied)
            {
                Vector3Int position = new Vector3Int(cell.x, cell.y, 0);
                Vector3 bottomLeft = floorTilemap.CellToLocal(position);
                Vector3 bottomRight = floorTilemap.CellToLocal(position + Vector3Int.right);
                Vector3 topLeft = floorTilemap.CellToLocal(position + Vector3Int.up);
                Vector3 topRight = floorTilemap.CellToLocal(position + Vector3Int.right + Vector3Int.up);
                Vector3 right = (bottomRight - bottomLeft).normalized * pixelWidth;
                Vector3 up = (topLeft - bottomLeft).normalized * pixelWidth;
                if (exterior.Contains(cell + Vector2Int.up))
                    AddStage4OutlineEdge(vertices, triangles, topLeft, topRight, up, pixelWidth);
                if (exterior.Contains(cell + Vector2Int.right))
                    AddStage4OutlineEdge(vertices, triangles, topRight, bottomRight, right, pixelWidth);
                if (exterior.Contains(cell + Vector2Int.down))
                    AddStage4OutlineEdge(vertices, triangles, bottomRight, bottomLeft, -up, pixelWidth);
                if (exterior.Contains(cell + Vector2Int.left))
                    AddStage4OutlineEdge(vertices, triangles, bottomLeft, topLeft, -right, pixelWidth);
            }

            stage4MapOutline = new GameObject("Stage4 Map Outer Outline");
            stage4MapOutline.layer = floorTilemap.gameObject.layer;
            stage4MapOutline.transform.SetParent(floorTilemap.transform, false);
            stage4MapOutlineMesh = new Mesh { name = "Stage4 Map Outer Outline" };
            if (vertices.Count > ushort.MaxValue)
                stage4MapOutlineMesh.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            stage4MapOutlineMesh.SetVertices(vertices);
            stage4MapOutlineMesh.SetTriangles(triangles, 0);
            stage4MapOutlineMesh.colors = Enumerable.Repeat(Color.white, vertices.Count).ToArray();
            stage4MapOutlineMesh.uv = new Vector2[vertices.Count];
            stage4MapOutlineMesh.RecalculateBounds();
            stage4MapOutline.AddComponent<MeshFilter>().sharedMesh = stage4MapOutlineMesh;
            MeshRenderer renderer = stage4MapOutline.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = activeTileData.stage4MapOutlineMaterial;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            TilemapRenderer floorRenderer = floorTilemap.GetComponent<TilemapRenderer>();
            renderer.sortingLayerID = floorRenderer != null ? floorRenderer.sortingLayerID : 0;
            // Draw behind the floor so corner joins never cover the map's artwork.
            renderer.sortingOrder = floorRenderer != null ? floorRenderer.sortingOrder - 1 : -11;
        }

        private static HashSet<Vector2Int> FindStage4ExteriorCells(HashSet<Vector2Int> occupied)
        {
            var exterior = new HashSet<Vector2Int>();
            if (occupied.Count == 0) return exterior;
            int minX = occupied.Min(cell => cell.x) - 1;
            int maxX = occupied.Max(cell => cell.x) + 1;
            int minY = occupied.Min(cell => cell.y) - 1;
            int maxY = occupied.Max(cell => cell.y) + 1;
            var pending = new Queue<Vector2Int>();
            Vector2Int first = new Vector2Int(minX, minY);
            exterior.Add(first);
            pending.Enqueue(first);
            Vector2Int[] directions = { Vector2Int.up, Vector2Int.right, Vector2Int.down, Vector2Int.left };
            while (pending.Count > 0)
            {
                Vector2Int current = pending.Dequeue();
                foreach (Vector2Int direction in directions)
                {
                    Vector2Int next = current + direction;
                    if (next.x < minX || next.x > maxX || next.y < minY || next.y > maxY ||
                        occupied.Contains(next) || !exterior.Add(next)) continue;
                    pending.Enqueue(next);
                }
            }
            return exterior;
        }

        private static void AddStage4OutlineEdge(List<Vector3> vertices, List<int> triangles,
            Vector3 from, Vector3 to, Vector3 outward, float width)
        {
            // Extend the ends by one pixel to close outer corner gaps. The floor hides inward overlap.
            Vector3 extension = (to - from).normalized * width;
            from -= extension;
            to += extension;
            int first = vertices.Count;
            vertices.Add(from);
            vertices.Add(to);
            vertices.Add(to + outward);
            vertices.Add(from + outward);
            triangles.Add(first); triangles.Add(first + 1); triangles.Add(first + 2);
            triangles.Add(first); triangles.Add(first + 2); triangles.Add(first + 3);
        }

        private void ClearStage4MapOutline()
        {
            if (stage4MapOutline != null)
            {
                stage4MapOutline.SetActive(false);
                if (Application.isPlaying) Destroy(stage4MapOutline);
                else DestroyImmediate(stage4MapOutline);
            }
            if (stage4MapOutlineMesh != null)
            {
                if (Application.isPlaying) Destroy(stage4MapOutlineMesh);
                else DestroyImmediate(stage4MapOutlineMesh);
            }
            stage4MapOutline = null;
            stage4MapOutlineMesh = null;
        }

        private void PaintPrefab(Vector2 roomCenter, Tilemap prefabTilemap)
        {
            if (prefabTilemap == null) return;

            // 프리팹 타일맵의 모든 타일을 순회합니다.
            foreach (Vector3Int tilePos in prefabTilemap.cellBounds.allPositionsWithin)
            {
                TileBase tile = prefabTilemap.GetTile(tilePos);
                if (tile != null)
                {
                    // 프리팹의 로컬 타일 위치를 월드 위치로 변환하여 그립니다.
                    Vector3Int worldPos = Vector3Int.RoundToInt(roomCenter) + tilePos;
                    floorTilemap.SetTile(worldPos, tile);
                }
            }
        }

        private GameObject GetRoomPrefab(RoomFirstDungeonGenerator.RoomType type, DungeonData dungeonData)
        {
            switch (type)
            {
                case RoomFirstDungeonGenerator.RoomType.Start:
                    return dungeonData.StartRoomPrefab;
                case RoomFirstDungeonGenerator.RoomType.Shop:
                    return dungeonData.ShopRoomPrefab;
                case RoomFirstDungeonGenerator.RoomType.Item:
                    return dungeonData.ItemRoomPrefab;
                case RoomFirstDungeonGenerator.RoomType.Boss:
                    return dungeonData.bossRoomPrefab;
                case RoomFirstDungeonGenerator.RoomType.Stage4Passage:
                    return dungeonData.isStage4FinalBoss ? dungeonData.stage4PassagePrefab : null;
                default:
                    return null;
            }
        }

        private bool ShouldSkipRoomObject(Transform target)
        {
            return target.GetComponent<Tilemap>() != null
                || target.GetComponent<Grid>() != null
                || target.GetComponent<BossSpawnPoint>() != null;
        }

        private void ClearChildren(Transform holder)
        {
            for (int i = holder.childCount - 1; i >= 0; i--)
            {
                Transform child = holder.GetChild(i);
                if (Application.isPlaying)
                {
                    Destroy(child.gameObject);
                }
                else
                {
                    DestroyImmediate(child.gameObject);
                }
            }
        }
    }
}
