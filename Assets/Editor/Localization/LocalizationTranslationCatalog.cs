using System.Collections.Generic;

namespace Nytherion.Editor.Localization
{
    internal readonly struct TranslationEntry
    {
        public readonly string Key;
        public readonly string Korean;
        public readonly string English;

        public TranslationEntry(string key, string korean, string english)
        {
            Key = key;
            Korean = korean;
            English = english;
        }
    }

    internal static class LocalizationTranslationCatalog
    {
        public static readonly IReadOnlyDictionary<string, TranslationEntry> UIEntries =
            new Dictionary<string, TranslationEntry>
            {
                ["ui.settings.language"] = new TranslationEntry("ui.settings.language", "언어 :", "Language :"),
                ["ui.settings.audio"] = new TranslationEntry("ui.settings.audio", "오디오", "Audio"),
                ["ui.settings.graphics"] = new TranslationEntry("ui.settings.graphics", "그래픽", "Graphics"),
                ["ui.settings.controls"] = new TranslationEntry("ui.settings.controls", "조작", "Controls"),
                ["ui.settings.master"] = new TranslationEntry("ui.settings.master", "전체 음량", "Master"),
                ["ui.settings.bgm"] = new TranslationEntry("ui.settings.bgm", "BGM", "BGM"),
                ["ui.settings.sfx"] = new TranslationEntry("ui.settings.sfx", "효과음", "SFX"),
                ["ui.settings.fullscreen"] = new TranslationEntry("ui.settings.fullscreen", "전체 화면 :", "Fullscreen :"),
                ["ui.settings.resolution"] = new TranslationEntry("ui.settings.resolution", "해상도 :", "Resolution :"),
                ["ui.common.close"] = new TranslationEntry("ui.common.close", "닫기", "Close"),
                ["ui.common.confirm"] = new TranslationEntry("ui.common.confirm", "확인", "Confirm"),
                ["ui.common.cancel"] = new TranslationEntry("ui.common.cancel", "취소", "Cancel"),
                ["ui.common.exit"] = new TranslationEntry("ui.common.exit", "종료", "Exit"),
                ["ui.common.resume"] = new TranslationEntry("ui.common.resume", "계속하기", "Resume"),
                ["ui.shop.title"] = new TranslationEntry("ui.shop.title", "상점", "Shop"),
                ["ui.shop.sell"] = new TranslationEntry("ui.shop.sell", "판매", "Sell"),
                ["ui.shop.no_items"] = new TranslationEntry("ui.shop.no_items", "판매 중인 아이템이 없습니다.", "No items on sale."),
                ["ui.shop.draw"] = new TranslationEntry("ui.shop.draw", "뽑기", "Draw"),
                ["ui.shop.draw_again"] = new TranslationEntry("ui.shop.draw_again", "다시 뽑기", "Draw Again"),
                ["ui.shop.draw_advanced"] = new TranslationEntry("ui.shop.draw_advanced", "고급 뽑기", "Advanced"),
                ["ui.shop.open_all"] = new TranslationEntry("ui.shop.open_all", "전체 열기", "Open All"),
                ["ui.shop.skip_hint"] = new TranslationEntry("ui.shop.skip_hint", "클릭하면 건너뛰기", "Click to skip"),
                ["ui.shop.not_enough_gold"] = new TranslationEntry("ui.shop.not_enough_gold", "골드가 부족합니다.", "Not enough gold."),
                ["ui.shop.not_enough_token"] = new TranslationEntry("ui.shop.not_enough_token", "토큰이 부족합니다.", "Not enough tokens."),
                ["ui.shop.bag_full"] = new TranslationEntry("ui.shop.bag_full", "가방에 빈칸이 5개 필요합니다.", "Need 5 empty bag slots."),
                ["ui.relic_gacha.interact"] = new TranslationEntry("ui.relic_gacha.interact", "유물 뽑기", "Relic Draw"),
                ["ui.relic_gacha.draw_1"] = new TranslationEntry("ui.relic_gacha.draw_1", "1회 뽑기", "Draw x1"),
                ["ui.relic_gacha.draw_10"] = new TranslationEntry("ui.relic_gacha.draw_10", "10회 뽑기", "Draw x10"),
                ["ui.relic_gacha.tap_to_open"] = new TranslationEntry("ui.relic_gacha.tap_to_open", "눌러서 열기", "Click to open"),
                ["ui.relic_gacha.open_all"] = new TranslationEntry("ui.relic_gacha.open_all", "전체 열기", "Open All"),
                ["ui.relic_gacha.duplicate_refund"] = new TranslationEntry("ui.relic_gacha.duplicate_refund", "중복 +{0}", "Dup +{0}"),
                ["ui.relic_gacha.not_enough_token"] = new TranslationEntry("ui.relic_gacha.not_enough_token", "토큰이 부족합니다.", "Not enough tokens."),
                ["ui.relic_gacha.return_hint"] = new TranslationEntry("ui.relic_gacha.return_hint", "빈 곳을 클릭하면 처음으로", "Click empty space to go back"),
                ["ui.dismantle.title"] = new TranslationEntry("ui.dismantle.title", "분해", "Dismantle"),
                ["ui.dismantle.relic_title"] = new TranslationEntry("ui.dismantle.relic_title", "유물 분해", "Relic Dismantle"),
                ["ui.dismantle.action"] = new TranslationEntry("ui.dismantle.action", "분해", "Dismantle"),
                ["ui.dismantle.reset"] = new TranslationEntry("ui.dismantle.reset", "초기화", "Reset"),
                ["ui.dismantle.bulk_stage"] = new TranslationEntry("ui.dismantle.bulk_stage", "일괄 등록", "Bulk Add"),
                ["ui.dismantle.empty_hint"] = new TranslationEntry("ui.dismantle.empty_hint", "분해할 장비를 끌어다 놓거나\n오른쪽 클릭하세요", "Drag or right-click\nequipment to dismantle."),
                ["ui.dismantle.expected_gold"] = new TranslationEntry("ui.dismantle.expected_gold", "예상 획득 골드: {0:N0} G", "Expected Gold: {0:N0} G"),
                ["ui.dismantle.rarity.common"] = new TranslationEntry("ui.dismantle.rarity.common", "일반 이하", "Up to Common"),
                ["ui.dismantle.rarity.uncommon"] = new TranslationEntry("ui.dismantle.rarity.uncommon", "고급 이하", "Up to Uncommon"),
                ["ui.dismantle.rarity.rare"] = new TranslationEntry("ui.dismantle.rarity.rare", "희귀 이하", "Up to Rare"),
                ["ui.dismantle.rarity.epic"] = new TranslationEntry("ui.dismantle.rarity.epic", "영웅 이하", "Up to Epic"),
                ["ui.dismantle.rarity.legendary"] = new TranslationEntry("ui.dismantle.rarity.legendary", "전설 이하", "Up to Legendary"),
                ["ui.gacha.title"] = new TranslationEntry("ui.gacha.title", "가챠", "Gacha"),
                ["ui.gacha.relic"] = new TranslationEntry("ui.gacha.relic", "유물", "Relic"),
                ["ui.gacha.relic_one"] = new TranslationEntry("ui.gacha.relic_one", "유물 x 1", "Relic x 1"),
                ["ui.gacha.relic_ten"] = new TranslationEntry("ui.gacha.relic_ten", "유물 x 10", "Relic x 10"),
                ["ui.gacha.weapon_one"] = new TranslationEntry("ui.gacha.weapon_one", "무기 x 1", "Weapon x 1"),
                ["ui.gacha.weapon_ten"] = new TranslationEntry("ui.gacha.weapon_ten", "무기 x 10", "Weapon x 10"),
                ["ui.progression.milestone"] = new TranslationEntry("ui.progression.milestone", "업적", "Awards"),
                ["ui.progression.completed_count"] = new TranslationEntry("ui.progression.completed_count", "{0} / {1}", "{0} / {1}"),
                ["ui.progression.relic_unlocked"] = new TranslationEntry("ui.progression.relic_unlocked", "{0} 해금", "{0}"),
                ["ui.tooltip.attack"] = new TranslationEntry("ui.tooltip.attack", "공격력: {0:F1}", "Attack: {0:F1}"),
                ["ui.tooltip.attack_speed"] = new TranslationEntry("ui.tooltip.attack_speed", "공격 속도: {0:0.##}", "Attack Speed: {0:0.##}"),
                ["ui.tooltip.additional_stats"] = new TranslationEntry("ui.tooltip.additional_stats", "추가 능력치", "Additional Stats"),
                ["ui.tooltip.inverted"] = new TranslationEntry("ui.tooltip.inverted", "반전됨!", "Inverted!"),
                ["ui.tooltip.skill_stats"] = new TranslationEntry("ui.tooltip.skill_stats", "Lv.{0} / 경험치 {1}/{2}\n피해 {3} / 쿨타임 {4}초 / 사거리 {5}\n\n{6}", "Lv.{0} / EXP {1}/{2}\nDamage {3} / Cooldown {4}s / Range {5}\n\n{6}"),
                ["ui.skill_tooltip.progress"] = new TranslationEntry("ui.skill_tooltip.progress", "Lv.{0} / 경험치 {1}/{2}", "Lv.{0} / EXP {1}/{2}"),
                ["ui.skill_tooltip.stats"] = new TranslationEntry("ui.skill_tooltip.stats", "피해  {0}\n쿨타임  {1}초", "Damage  {0}\nCooldown  {1}s"),
                ["ui.tooltip.milestone.completed"] = new TranslationEntry("ui.tooltip.milestone.completed", "달성 완료", "Completed"),
                ["ui.tooltip.milestone.in_progress"] = new TranslationEntry("ui.tooltip.milestone.in_progress", "진행 중 ({0} / {1})", "In progress ({0} / {1})"),
                ["ui.tooltip.milestone.content"] = new TranslationEntry("ui.tooltip.milestone.content", "{0}\n\n상태: {1}", "{0}\n\nStatus: {1}"),
                ["ui.tooltip.reward.skill"] = new TranslationEntry("ui.tooltip.reward.skill", "\n보상: {0} 스킬 획득", "\nReward: Unlock {0}"),
                ["ui.tooltip.reward.relic_unlock"] = new TranslationEntry("ui.tooltip.reward.relic_unlock", "\n보상: {0} 유물이 상자 뽑기에 추가", "\nReward: {0} relic added to chest pool"),
                ["ui.milestone_tooltip.chip.done"] = new TranslationEntry("ui.milestone_tooltip.chip.done", "달성", "Done"),
                ["ui.milestone_tooltip.reward.header"] = new TranslationEntry("ui.milestone_tooltip.reward.header", "보상", "Reward"),
                ["ui.tooltip.reward.gold"] = new TranslationEntry("ui.tooltip.reward.gold", "\n보상: 골드 {0}", "\nReward: {0} Gold"),
                ["ui.tooltip.reward.token"] = new TranslationEntry("ui.tooltip.reward.token", "\n보상: 토큰 {0}", "\nReward: {0} Tokens"),
                ["ui.relic.effect_description_missing"] = new TranslationEntry("ui.relic.effect_description_missing", "효과 설명이 설정되지 않았습니다.", "No effect description has been configured."),
                ["ui.relic.transcendence.active"] = new TranslationEntry("ui.relic.transcendence.active", "\n활성화됨", "\nActive"),
                ["ui.relic.transcendence.inactive"] = new TranslationEntry("ui.relic.transcendence.inactive", "\n활성 조건 미달", "\nActivation requirements not met"),
                ["ui.stat.maxHealth"] = new TranslationEntry("ui.stat.maxHealth", "최대 체력", "Max Health"),
                ["ui.stat.maxMana"] = new TranslationEntry("ui.stat.maxMana", "최대 마나", "Max Mana"),
                ["ui.stat.skillDamageMultiplier"] = new TranslationEntry("ui.stat.skillDamageMultiplier", "스킬 피해", "Skill Damage"),
                ["ui.stat.skillCooldownMultiplier"] = new TranslationEntry("ui.stat.skillCooldownMultiplier", "스킬 쿨타임", "Skill Cooldown"),
                ["ui.skill.mana_cost"] = new TranslationEntry("ui.skill.mana_cost", "마나 : [{0}]", "Mana : [{0}]"),
                ["ui.skill.equipped"] = new TranslationEntry("ui.skill.equipped", "장착", "Equipped"),
                ["ui.skill.storage"] = new TranslationEntry("ui.skill.storage", "보관함", "Storage"),
                ["ui.stat.manaRegenPerSecond"] = new TranslationEntry("ui.stat.manaRegenPerSecond", "초당 마나 회복", "Mana Regen / sec"),
                ["ui.stat.defense"] = new TranslationEntry("ui.stat.defense", "방어력", "Defense"),
                ["ui.stat.moveSpeed"] = new TranslationEntry("ui.stat.moveSpeed", "이동 속도", "Move Speed"),
                ["ui.stat.meleeDamage"] = new TranslationEntry("ui.stat.meleeDamage", "근접 공격력", "Melee Damage"),
                ["ui.stat.rangedDamage"] = new TranslationEntry("ui.stat.rangedDamage", "공격력", "Attack"),
                ["ui.stat.meleeSpeed"] = new TranslationEntry("ui.stat.meleeSpeed", "근접 공격 속도", "Melee Attack Speed"),
                ["ui.stat.rangedSpeed"] = new TranslationEntry("ui.stat.rangedSpeed", "공격 속도", "Attack Speed"),
                ["ui.stat.extraProjectiles"] = new TranslationEntry("ui.stat.extraProjectiles", "추가 투사체 수", "Extra Projectiles"),
                ["ui.stat.projectileSizeMultiplier"] = new TranslationEntry("ui.stat.projectileSizeMultiplier", "효과 범위 증가", "Area of Effect"),
                ["ui.stat.lifesteal"] = new TranslationEntry("ui.stat.lifesteal", "생명력 흡수", "Lifesteal"),
                ["ui.stat.chargeTimeReduction"] = new TranslationEntry("ui.stat.chargeTimeReduction", "충전 시간 감소", "Charge Reduction"),
                ["ui.stat.critChance"] = new TranslationEntry("ui.stat.critChance", "치명타 확률", "Critical Chance"),
                ["ui.stat.critDamageMultiplier"] = new TranslationEntry("ui.stat.critDamageMultiplier", "치명타 피해량", "Critical Damage")
            };

        public static readonly IReadOnlyDictionary<string, TranslationEntry> StaticTextBySource =
            new Dictionary<string, TranslationEntry>
            {
                ["Close"] = UIEntries["ui.common.close"],
                ["Confirm"] = UIEntries["ui.common.confirm"],
                ["Cancel"] = UIEntries["ui.common.cancel"],
                ["Exit"] = UIEntries["ui.common.exit"],
                ["계속하기"] = UIEntries["ui.common.resume"],
                ["Audio"] = UIEntries["ui.settings.audio"],
                ["Graphic"] = UIEntries["ui.settings.graphics"],
                ["Graphics"] = UIEntries["ui.settings.graphics"],
                ["Controls"] = UIEntries["ui.settings.controls"],
                ["조작키"] = UIEntries["ui.settings.controls"],
                ["Master"] = UIEntries["ui.settings.master"],
                ["BGM"] = UIEntries["ui.settings.bgm"],
                ["SFX"] = UIEntries["ui.settings.sfx"],
                ["Fullscreen :"] = UIEntries["ui.settings.fullscreen"],
                ["Resolution :"] = UIEntries["ui.settings.resolution"],
                ["상점"] = UIEntries["ui.shop.title"],
                ["Sell"] = UIEntries["ui.shop.sell"],
                ["No items on sale"] = UIEntries["ui.shop.no_items"],
                ["No items on sale."] = UIEntries["ui.shop.no_items"],
                ["가챠"] = UIEntries["ui.gacha.title"],
                ["유물"] = UIEntries["ui.gacha.relic"],
                ["Relic"] = UIEntries["ui.gacha.relic"],
                ["Relic x 1"] = UIEntries["ui.gacha.relic_one"],
                ["Relic x 10"] = UIEntries["ui.gacha.relic_ten"],
                ["Weapon x 1"] = UIEntries["ui.gacha.weapon_one"],
                ["Weapon x 10"] = UIEntries["ui.gacha.weapon_ten"],
                ["장착"] = UIEntries["ui.skill.equipped"],
                ["보관함"] = UIEntries["ui.skill.storage"]
            };

        public static readonly IReadOnlyDictionary<string, (string Korean, string English)> Skills =
            new Dictionary<string, (string, string)>
            {
                ["skill_shadow_bind"] = ("어둠의 속박", "Shadow Bind"),
                ["skill_healing_spring"] = ("치유의 샘", "Healing Spring"),
                ["skill_armor_break"] = ("방어 파괴", "Armor Break"),
                ["skill_cross_slash"] = ("교차 베기", "Cross Slash"),
                ["skill_rapier_flurry"] = ("연속 찌르기", "Rapier Flurry"),
                ["skill_tidal_wave"] = ("해일", "Tidal Wave"),
                ["skill_water_prison"] = ("물감옥", "Water Prison"),
                ["skill_shield_bash"] = ("실드 배쉬", "Shield Bash"),
                ["skill_holy_sword"] = ("신성검", "Divine Sword"),
                ["skill_bubble_shield"] = ("비눗방울", "Bubble Shield"),
                ["skill_decoy"] = ("허수아비", "Decoy"),
                ["skill_fire_bolt"] = ("파이어볼", "Fireball"),
                ["skill_poison_drop"] = ("독방울", "Poison Drop"),
                ["skill_fire_storm"] = ("파이어 스톰", "Fire Storm"),
                ["skill_aura"] = ("오라", "Aura"),
                ["skill_blackhole"] = ("블랙홀", "Black Hole"),
                ["skill_lifesteal"] = ("생명력 흡수", "Lifesteal"),
                ["skill_meteor_strike"] = ("유성우", "Meteor Strike"),
                ["skill_multishot"] = ("다중 사격", "Multi Shot"),
                ["skill_overdrive"] = ("폭주", "Overdrive"),
                ["skill_shadow_clone"] = ("그림자 분신", "Shadow Clone"),
                ["skill_souleater"] = ("영혼 포식자", "Soul Eater"),
                ["skill_turret"] = ("루티", "Rooti"),
                ["skill_pyro_tank"] = ("폭열 전차", "Pyro Tank"),
                ["skill_chain_ignition"] = ("연쇄 점화", "Chain Ignition")
            };

        public static readonly IReadOnlyDictionary<string, string> SkillKoreanDescriptions =
            new Dictionary<string, string>
            {
                ["skill_shadow_bind"] = "주변의 어둠 상태인 적들을 속박합니다.",
                ["skill_healing_spring"] = "샘 위에 서 있으면 주기적으로 체력을 회복합니다.",
                ["skill_armor_break"] = "적의 방어를 무너뜨려 받는 피해를 증가시킵니다.",
                ["skill_cross_slash"] = "조준한 적을 교차로 두 번 벱니다.",
                ["skill_rapier_flurry"] = "전방 부채꼴 범위의 적을 연속으로 찌릅니다.",
                ["skill_tidal_wave"] = "가까운 적에게 파도를 일으켜 피해를 줍니다.",
                ["skill_water_prison"] = "주변 적들을 물감옥에 가둡니다.",
                ["skill_shield_bash"] = "실드를 앞세워 돌진하며 적을 밀쳐내고 피해를 줍니다.",
                ["skill_holy_sword"] = "일정 시간 동안 화면 안의 적에게 주기적으로 성검을 떨어뜨립니다.",
                ["skill_poison_drop"] = "독방울을 떨어뜨려 범위 안의 적에게 피해와 독 효과를 부여합니다.",
                ["skill_fire_storm"] = "마우스 위치에 화염 폭풍을 일으켜 범위 안의 적에게 지속적으로 화염 피해를 줍니다.",
                ["skill_bubble_shield"] = "피해를 흡수하는 비눗방울 생성",
                ["skill_decoy"] = "주변 적을 유인하는 허수아비 소환",
                ["skill_aura"] = "주변 적에게 지속 피해를 주는 오라 생성",
                ["skill_blackhole"] = "적을 끌어당기며 피해를 주는 블랙홀 생성",
                ["skill_lifesteal"] = "일정 시간 공격 피해로 체력 회복",
                ["skill_meteor_strike"] = "시전 순간 카메라 안의 모든 적을 조준해 운석을 하나씩 시간차로 떨어뜨립니다. 레벨이 오를수록 피해량이 증가합니다.",
                ["skill_multishot"] = "추가 투사체 발사",
                ["skill_overdrive"] = "일정 시간 공격력, 공격 속도와 대시 속도 증가",
                ["skill_shadow_clone"] = "함께 공격하는 그림자 분신 소환",
                ["skill_souleater"] = "적을 처치할수록 강해지는 투사체 발사",
                ["skill_turret"] = "적을 자동으로 공격하는 루티를 소환합니다.",
                ["skill_pyro_tank"] = "적에게 돌진해 폭발하는 전차 소환",
                ["skill_chain_ignition"] = "조준 방향으로 연속 화염 폭발"
            };

        public static readonly IReadOnlyDictionary<string, string> SkillEnglishDescriptions =
            new Dictionary<string, string>
            {
                ["skill_shadow_bind"] = "Bind nearby enemies affected by Darkness.",
                ["skill_healing_spring"] = "Periodically restore health while standing in the spring.",
                ["skill_armor_break"] = "Break an enemy’s defenses to increase the damage it takes.",
                ["skill_cross_slash"] = "Slash the targeted enemy twice in a cross pattern.",
                ["skill_rapier_flurry"] = "Repeatedly thrust at enemies in a cone ahead.",
                ["skill_tidal_wave"] = "Strike the nearest enemy with waves.",
                ["skill_water_prison"] = "Trap nearby enemies in water spheres.",
                ["skill_shield_bash"] = "Charge forward with a shield, pushing and damaging enemies.",
                ["skill_holy_sword"] = "Periodically drop holy swords on enemies in camera view for a duration.",
                ["skill_poison_drop"] = "Drops a poison glob that damages and poisons enemies in an area.",
                ["skill_fire_storm"] = "Creates a fire storm at the cursor that repeatedly deals fire damage to enemies in its area.",
                ["skill_bubble_shield"] = "Creates a damage-absorbing bubble shield.",
                ["skill_decoy"] = "Summons a decoy that taunts nearby enemies.",
                ["skill_aura"] = "Creates an aura that damages nearby enemies.",
                ["skill_blackhole"] = "Creates a black hole that pulls in and damages enemies.",
                ["skill_lifesteal"] = "Temporarily restores health by dealing damage.",
                ["skill_meteor_strike"] = "Targets every enemy in view when cast, dropping a meteor on each in quick succession. Damage increases with skill level.",
                ["skill_multishot"] = "Fires extra projectiles.",
                ["skill_overdrive"] = "Temporarily boosts attack, attack speed and dash speed.",
                ["skill_shadow_clone"] = "Summons a shadow clone that attacks alongside you.",
                ["skill_souleater"] = "Fires a projectile that grows stronger with each kill.",
                ["skill_turret"] = "Summons Rooti to automatically attack enemies.",
                ["skill_pyro_tank"] = "Summons a tank that charges at enemies and explodes.",
                ["skill_chain_ignition"] = "Unleashes successive fire explosions toward your aim."
            };

        public static readonly IReadOnlyDictionary<string, TranslationEntry> Milestones =
            new Dictionary<string, TranslationEntry>
            {
                ["AS"] = new TranslationEntry("AS", "공격 속도 증가", "Attack Speed Boost"),
                ["Atk_Buff"] = new TranslationEntry("Atk_Buff", "공격력 강화", "Attack Buff"),
                ["Aura"] = new TranslationEntry("Aura", "오라", "Aura"),
                ["Blackhole"] = new TranslationEntry("Blackhole", "블랙홀", "Black Hole"),
                ["Dash_CD"] = new TranslationEntry("Dash_CD", "대시 재사용 대기시간 감소", "Dash Cooldown Reduction"),
                ["Laser"] = new TranslationEntry("Laser", "레이저", "Laser"),
                ["Lifesteal"] = new TranslationEntry("Lifesteal", "생명력 흡수", "Lifesteal"),
                ["Shadow_Clone"] = new TranslationEntry("Shadow_Clone", "그림자 분신", "Shadow Clone"),
                ["Soul_Eater"] = new TranslationEntry("Soul_Eater", "영혼 포식자", "Soul Eater"),
                ["Turret"] = new TranslationEntry("Turret", "포탑", "Turret"),
                ["BreakingThePiggy"] = new TranslationEntry("BreakingThePiggy", "저금통 터는 날", "Breaking the Piggy Bank"),
                ["CenterOfAttention"] = new TranslationEntry("CenterOfAttention", "주인공 체질", "Center of Attention"),
                ["ComfyCorner"] = new TranslationEntry("ComfyCorner", "아늑한 구석탱이", "Comfy Corner"),
                ["Drone"] = new TranslationEntry("Drone", "슬라임 소환수", "Slime Companion"),
                ["EvenTempered"] = new TranslationEntry("EvenTempered", "짝이 맞아야 직성이 풀림", "Even-Tempered"),
                ["ExpiredCoupon"] = new TranslationEntry("ExpiredCoupon", "이거 기한 지났는데요", "Isn't This Expired?"),
                ["milestone_first_steps"] = new TranslationEntry("milestone_first_steps", "첫 걸음마", "First Steps"),
                ["milestone_giant_slayer"] = new TranslationEntry("milestone_giant_slayer", "거인 사냥꾼", "Giant Slayer"),
                ["GlassCannon"] = new TranslationEntry("GlassCannon", "진짜 유리몸", "True Glass Cannon"),
                ["milestone_gold_collector_1"] = new TranslationEntry("milestone_gold_collector_1", "골드 수집가 I", "Gold Collector I"),
                ["milestone_kill_100"] = new TranslationEntry("milestone_kill_100", "적 100마리 처치", "Defeat 100 Enemies"),
                ["LuckOverdose"] = new TranslationEntry("LuckOverdose", "오늘의 행운아", "Lucky Day"),
                ["milestone_nytherion_conqueror"] = new TranslationEntry("milestone_nytherion_conqueror", "심연의 정복자", "Conqueror of the Abyss"),
                ["PouchLeak"] = new TranslationEntry("PouchLeak", "주머니가 샌다?", "Leaky Pouch?"),
                ["milestone_relic_collector"] = new TranslationEntry("milestone_relic_collector", "던전의 정복자", "Dungeon Conqueror"),
                ["milestone_rich_man"] = new TranslationEntry("milestone_rich_man", "재벌 데뷔", "Tycoon Debut"),
                ["milestone_skill_expert_1"] = new TranslationEntry("milestone_skill_expert_1", "스킬 전문가 I", "Skill Expert I"),
                ["milestone_skill_master"] = new TranslationEntry("milestone_skill_master", "마법 학회 졸업", "Arcane Academy Graduate"),
                ["SocialDistancing"] = new TranslationEntry("SocialDistancing", "사회적 거리두기", "Social Distancing"),
                ["milestone_speedrunner"] = new TranslationEntry("milestone_speedrunner", "속도광", "Speedrunner"),
                ["milestone_survivor"] = new TranslationEntry("milestone_survivor", "산전수전", "Battle-Hardened"),
                ["milestone_untouchable"] = new TranslationEntry("milestone_untouchable", "무결점 보스 격파", "Flawless Boss Victory"),
                ["YarnUntangler"] = new TranslationEntry("YarnUntangler", "실타래 풀기 장인", "Master Yarn Untangler"),
                ["achv_boss_knight"] = new TranslationEntry("achv_boss_knight", "첫 관문", "First Gate"),
                ["achv_boss_demon_slime"] = new TranslationEntry("achv_boss_demon_slime", "불길을 넘어", "Through Fire"),
                ["achv_boss_witch"] = new TranslationEntry("achv_boss_witch", "마녀 사냥", "Witch Hunt"),
                ["achv_boss_game_master"] = new TranslationEntry("achv_boss_game_master", "마지막 판", "Final Round"),
                ["achv_kill_300"] = new TranslationEntry("achv_kill_300", "사냥꾼", "Hunter"),
                ["achv_statue_trial"] = new TranslationEntry("achv_statue_trial", "시련 완수", "Trial Complete"),
                ["achv_crystal_defense"] = new TranslationEntry("achv_crystal_defense", "파수꾼", "Guardian"),
                ["achv_skill_run_100"] = new TranslationEntry("achv_skill_run_100", "주문 난사", "Barrage"),
                ["achv_set_6"] = new TranslationEntry("achv_set_6", "짝 맞추기", "Set Master"),
                ["achv_relic_15"] = new TranslationEntry("achv_relic_15", "빈틈없이", "Full Board"),
                ["achv_low_health_boss"] = new TranslationEntry("achv_low_health_boss", "벼랑 끝", "On the Brink"),
                ["achv_no_hit_boss"] = new TranslationEntry("achv_no_hit_boss", "무상처", "Untouched"),
                ["achv_no_relic_knight"] = new TranslationEntry("achv_no_relic_knight", "빈손", "Bare-Handed"),
                ["achv_one_weapon_clear"] = new TranslationEntry("achv_one_weapon_clear", "한 우물", "One Weapon")
            };

        public static readonly IReadOnlyDictionary<string, string> MilestoneEnglishConditions =
            new Dictionary<string, string>
            {
                ["achv_boss_knight"] = "Defeat Knight",
                ["achv_boss_demon_slime"] = "Slay Demon Slime",
                ["achv_boss_witch"] = "Defeat Witch",
                ["achv_boss_game_master"] = "Slay Game Master",
                ["achv_kill_300"] = "Slay 300 enemies",
                ["achv_statue_trial"] = "Beat Statue Trial",
                ["achv_crystal_defense"] = "Defend Crystal",
                ["achv_skill_run_100"] = "100 skills (1 run)",
                ["achv_set_6"] = "6 same-set relics",
                ["achv_relic_15"] = "Equip 15 relics",
                ["achv_low_health_boss"] = "Boss at 10% HP",
                ["achv_no_hit_boss"] = "No-hit boss clear",
                ["achv_no_relic_knight"] = "Relicless Knight",
                ["achv_one_weapon_clear"] = "One-weapon clear"
            };

        public static readonly IReadOnlyDictionary<string, string> MilestoneEnglishDescriptions =
            new Dictionary<string, string>
            {
                ["BreakingThePiggy"] = "Reach the maximum +10 attack bonus from 'Golden Coin'.",
                ["CenterOfAttention"] = "Place 'Center Pebble' in the exact center of the relic board.",
                ["ComfyCorner"] = "Clear a stage with 'Corner Pebble' placed along the edge of the board.",
                ["Drone"] = "Acquire the Slime Companion relic.",
                ["EvenTempered"] = "Trigger the effect of 'Squeaky Gear'.",
                ["ExpiredCoupon"] = "Draw 10 equipment pieces from the shop while 'Coupon Fragment' is equipped.",
                ["milestone_first_steps"] = "Clear the first floor of the dungeon.",
                ["milestone_giant_slayer"] = "Defeat the dungeon boss and clear floor 3.",
                ["GlassCannon"] = "Defeat a boss while 'Glass Sword' is equipped and maximum health is locked to 50.",
                ["milestone_gold_collector_1"] = "Collect a total of 1,000 gold in the dungeon.",
                ["milestone_kill_100"] = "Defeat 100 enemies in the dungeon.",
                ["LuckOverdose"] = "Reset dash cooldown with 'Four-Leaf Clover' at least 3 times in a single battle.",
                ["milestone_nytherion_conqueror"] = "Defeat the powerful guardian on the final fifth floor and conquer the depths of Nytherion.",
                ["PouchLeak"] = "Trigger the effect of 'Torn Pouch' a total of 15 times.",
                ["milestone_relic_collector"] = "Conquer the dungeon's midpoint on floor 3 a total of 3 times.",
                ["milestone_rich_man"] = "Collect a total of 5,000 gold during dungeon runs.",
                ["milestone_skill_expert_1"] = "Use skills a total of 50 times in the dungeon.",
                ["milestone_skill_master"] = "Cast skills a total of 200 times during dungeon runs.",
                ["SocialDistancing"] = "Trigger 'Long Branch' while all four adjacent slots are empty.",
                ["milestone_speedrunner"] = "Reach 300 seconds (5 minutes) of total play time.",
                ["milestone_survivor"] = "Take a total of 1,000 damage from enemy attacks.",
                ["milestone_untouchable"] = "Reach floor 5 and prove your mastery of survival.",
                ["YarnUntangler"] = "Clear a room with 'Tangled Yarn' equipped and at least 3 additional relics across series, excluding the first relic in each series.",
                ["achv_boss_knight"] = "Defeat the boss Knight.",
                ["achv_boss_demon_slime"] = "Defeat the boss Demon Slime.",
                ["achv_boss_witch"] = "Defeat the boss Witch.",
                ["achv_boss_game_master"] = "Defeat the final boss Game Master.",
                ["achv_kill_300"] = "Defeat a total of 300 enemies.",
                ["achv_statue_trial"] = "Complete all stages of a Statue Trial to the very end.",
                ["achv_crystal_defense"] = "Successfully defend the Crystal in a Crystal Defense encounter.",
                ["achv_skill_run_100"] = "Successfully use skills 100 times in a single run.",
                ["achv_set_6"] = "Equip 6 relics belonging to the same set at once.",
                ["achv_relic_15"] = "Equip 15 relics on the relic board at once.",
                ["achv_low_health_boss"] = "Defeat any boss while alive at 10% or less of max health.",
                ["achv_no_hit_boss"] = "Defeat any boss without taking health or shield damage from spawn to defeat.",
                ["achv_no_relic_knight"] = "Defeat the Knight with 0 relics equipped on the board from start to finish.",
                ["achv_one_weapon_clear"] = "Defeat the Game Master while keeping the same weapon type equipped for every enemy kill in the run."
            };

        public static readonly IReadOnlyDictionary<string, string> RelicEnglishDescriptions =
            new Dictionary<string, string>
            {
                ["Blue Mushroom"] = "Melee attack +10%, defense +5.",
                ["CouponPiece"] = "[Shop]\n• Shop draw gold cost -15%",
                ["Fugitive's Flask"] = "Move speed permanently +5%.",
                ["Leather Bracelet"] = "[Melee Weapon Equipped]\n• Attack Damage +5% (+1% / Lv)",
                ["Mysterious Flask"] = "Dash cooldown -8%.",
                ["Mystical Crystal"] = "All base stats +6%.",
                ["Golden Chalice"] = "Ranged projectiles +2, ranged attack speed +10%.",
                ["WornShield"] = "Slightly boosts base defense.",
                ["Pouch of Abundance"] = "Ranged projectiles +1, ranged attack +5%.",
                ["Skull Ring"] = "Critical damage +25%.",
                ["Starlight Shard"] = "Critical chance +5%.",
                ["Stone Mask"] = "Maximum health +15 (+5 per level).",
                ["Thread Spindle"] = "Weapon and skill charge time -15%.",
                ["Watcher's Eye"] = "Ranged attack speed +8%.",
                ["Golden Orb"] = "Ranged attack +10%, ranged attack speed +5%.",
                ["Wyvern Emblem"] = "[Melee Weapon Equipped]\n• Attack Speed +15% (+3% / Lv)",
                ["Wooden Totem"] = "Ranged physical damage +5%."
            };

        public static readonly IReadOnlyDictionary<string, string> ItemKoreanNames =
            new Dictionary<string, string>
            {
            };

        public static readonly IReadOnlyDictionary<string, string> EnemyKoreanNames =
            new Dictionary<string, string>
            {
                ["Melee"] = "근접형",
                ["Ranged"] = "원거리형",
                ["Hybrid"] = "혼합형"
            };
    }
}
