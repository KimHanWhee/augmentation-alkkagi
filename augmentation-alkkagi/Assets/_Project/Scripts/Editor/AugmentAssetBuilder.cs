using System.Collections.Generic;
using Alkkagi.Augments;
using Alkkagi.Core;
using Alkkagi.Core.Augments;
using Alkkagi.Gameplay.Augments;
using UnityEditor;
using UnityEngine;

namespace Alkkagi.Editor
{
    /// <summary>
    /// Creates (or updates) the augment assets and the library from docs/GDD.md §4.6.
    /// Numbers are starting points for tuning; edit the assets afterwards, rerunning only resets text and ids.
    /// </summary>
    public static class AugmentAssetBuilder
    {
        public const string Folder = "Assets/_Project/Data/Augments";
        public const string LibraryPath = Folder + "/AugmentLibrary.asset";

        [MenuItem("Alkkagi/Build Augment Assets")]
        public static void Build()
        {
            if (!AssetDatabase.IsValidFolder(Folder)) AssetDatabase.CreateFolder("Assets/_Project/Data", "Augments");

            var augments = new List<Augment>
            {
                Make<StatAugment>("heavy", "무거운 돌", "내 돌의 질량이 1.5배가 됩니다.\n잘 밀리지 않고, 부딪힌 돌을 더 세게 밀어냅니다.",
                    so =>
                    {
                        SetFloat(so, "_massMultiplier", 1.5f);
                        // Speed = impulse / mass: the same scale on the shot keeps the launch as fast as a plain stone's.
                        SetFloat(so, "_impulseMultiplier", 1.5f);
                    }),
                Make<StatAugment>("power_up", "강타", "발사 세기가 20% 강해집니다.",
                    so => SetFloat(so, "_impulseMultiplier", 1.2f)),
                Make<KnockbackAugment>("knockback", "철권", "상대 돌을 밀어내는 힘이 1.4배 강해집니다.", null),
                Make<CushionAugment>("cushion", "쿠션", "라운드마다 한 번, 판 밖으로 나가는 내 돌을 튕겨 돌려보냅니다.",
                    so => SetInt(so, "_chargesPerRound", 1)),
                Make<FreezeAugment>("freeze", "얼음!", "조준 중 사용 · 라운드 1회\n지정한 돌 하나(자신/상대 돌 모두 가능)를 2턴 동안 얼립니다. 얼린 돌은 쏠 수 없고 밀리지도 않습니다.",
                    so =>
                    {
                        SetInt(so, "_chargesPerRound", 1);
                        so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                                                so.FindProperty("_targetEffectId").stringValue = StoneEffects.Frozen;
                        SetInt(so, "_targetEffectTurns", 2);
                    }),
                Make<BrakeAugment>("brake", "멈춰!", "발사 후 사용 · 라운드 2회\n굴러가는 내 돌을 즉시 멈춥니다.",
                    so =>
                    {
                        SetInt(so, "_chargesPerRound", 2);
                        so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Simulating;
                        so.FindProperty("_target").enumValueIndex = (int)AugmentTarget.None;
                    }),
            };

            augments.Add(Make<LastStandAugment>("last_stand", "아~아 이런 데서 쓰고 싶진 않았는데!",
                "내 돌이 1개 남으면 그 돌이 강해집니다.\n(무게 2배, 날아가는 속도 +30%)\n돌이 다시 2개 이상이 되면 사라집니다.", null));
            // Visual references are wired on every build (not tuning numbers).
            SetObject(augments[augments.Count - 1], "_auraMaterial", FlameMaterial());
            augments.Add(Make<RopeAugment>("rope", "로프 반동",
                "내가 쏜 돌이 다른 돌에 닿기 전에는 판 밖으로 나가지 않고 튕겨 돌아옵니다.\n튕길 때마다 50% 빨라집니다(최대 3번). 3번 튕긴 후 속도가 점차 줄어듭니다.", null));

            augments.Add(Make<StealAugment>("steal", "알을 가져가",
                "조준 중 사용 · 라운드 1회\n이번 턴에 내 돌로 맞춘 상대 돌이 이번 라운드 동안 내 돌이 됩니다.", so => ConfigureTurnEffect(so, AugmentTurnEffect.ConvertHitStones)));
            augments.Add(Make<TurnEffectAugment>("copy", "돌이 복사가 된다고",
                "조준 중 사용 · 라운드 1회\n이번 턴에 내 돌이 상대 돌과 처음 부딪히면 내 돌이 하나 복사됩니다.\n상대 돌을 못 내보내면 상대 돌도 복사돼요.", so => ConfigureTurnEffect(so, AugmentTurnEffect.CopyOnFirstHit)));

            augments.Add(Make<TurnEffectAugment>("jinbo", "진짜 보내야 돼! 진.보!",
                "조준 중 사용 · 라운드 1회\n이번 턴에 상대 돌을 내보내면 원하는 빈 곳에 내 돌을 하나 놓습니다.\n못 내보내면 그 라운드를 패배합니다.", so => ConfigureTurnEffect(so, AugmentTurnEffect.KnockoutOrLose)));
            augments.Add(Make<CornerWinAugment>("corner_world", "내가 만든 내 세상이야",
                "내 돌이 판 모서리 구역에서 3턴을 버티면 그 라운드를 바로 이깁니다.\n(들어간 턴 포함, 밀려나면 처음부터)\n모서리 구역은 나에게만 보여요.", null));
            augments.Add(Make<RewindAugment>("mirror", "깨져라, 경화수월",
                "라운드마다 한 번, 내 돌이 판 밖으로 나가면 자동 발동.\n내 돌을 모두 그 턴 전 자리로 되돌리고(상대 돌은 그대로), 다음 턴을 내가 가져옵니다.",
                so => SetInt(so, "_chargesPerRound", 1)));

            augments.Add(Make<HawaiiAugment>("hawaii", "니가 가라 하와이",
                "라운드마다 한 번, 내 돌이 판 밖으로 나가면 자동 발동.\n그 돌과 가장 가까운 상대 돌이 대신 나가고, 내 돌은 그 자리로 옮겨집니다.",
                so => SetInt(so, "_chargesPerRound", 1)));
            augments.Add(Make<DomainAugment>("domain", "영역전개",
                "조준 중 사용 · 라운드 1회\n판 위의 원하는 곳에 내 영역을 3턴 동안 펼칩니다.\n영역 안에서 내 돌은 훨씬 세게 쏘고 훨씬 묵직해져요.\n영역 안의 상대 돌은 가벼워져 잘 튕겨 나가고, 약하게 쏘며, 상대가 쏠 때 느려져요.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                    SetFloat(so, "_zoneRadius", 1.8f);
                    SetInt(so, "_zoneTurns", 3);
                }));
            augments.Add(Make<EnergyWaveAugment>("energy_wave", "에네르기파",
                "조준 중 사용 · 라운드 1회\n이번 턴에는 돌을 쏘는 대신 조준한 방향으로 충격파를 날립니다.\n처음 맞은 돌을 강하게 밀어내고, 내 돌은 제자리에 있어요.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                }));

            augments.Add(Make<PassiveBlockAugment>("tasty_hand", "그건 증강이 맛있는 거잖아! 샷이 맛있어야지!!!",
                "조준 중 사용 · 라운드 1회\n2턴 동안 상대 전원의 패시브 증강 효과를 끕니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                    SetInt(so, "_suppressPassiveTurns", 2);
                }));

            augments.Add(Make<ReturnChanceAugment>("dolbao", "돌바오 돌아오는 주파수",
                "내 돌 중 아웃된 돌이 있으면 내 턴마다 중첩이 쌓입니다.\n1중첩당 발동 확률이 7.5%씩 오르고, 발동하면 잃은 돌 하나가 판 중앙 근처로 돌아옵니다. (발동 시 중첩 초기화)", null));
            augments.Add(Make<BorrowAugment>("talk", "대화가 된다 대화가 돼",
                "라운드 1회\n상대가 가진 액티브 증강을 하나 골라 빌려 씁니다.\n빌린 증강의 사용 시점·대상을 그대로 따르고, 상대의 남은 횟수는 줄지 않아요.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                }));

            augments.Add(Make<IgnitePassAugment>("ignite_pass", "이그나이트 패스",
                "조준 중 사용 · 라운드 1회\n이번 샷이 다른 내 돌을 맞히면, 쏜 돌을 가장 가까운 상대 돌을 향해 2배 속도로 튕겨냅니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                }));

            augments.Add(Make<InTheZoneAugment>("in_the_zone", "존",
                "조준 중 사용 · 라운드 1회\n지정한 내 돌이 3턴 동안 아웃되지 않고 상대 돌에 밀리지 않으며,\n돌이 대폭 강화(무게 2배 · 넉백 1.5배 · 파워 +30%)됩니다. 효과가 끝나면 돌은 깨집니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                    so.FindProperty("_targetEffectId").stringValue = StoneEffects.InTheZone;
                    SetInt(so, "_targetEffectTurns", 3);
                }));

            augments.Add(Make<IronHeartAugment>("iron_heart", "철심",
                "라운드 1회\n이번 라운드에 처음 아웃된 내 돌이 3턴 뒤 처음 자리로 돌아옵니다.\n돌아온 뒤로는 내 돌 모두에게 버프(무게 +30% · 파워 +15%)를 줍니다.",
                so => SetInt(so, "_chargesPerRound", 1)));

            augments.Add(Make<MeteorJamAugment>("meteor_jam", "메테오 잼",
                "조준 중 사용 · 라운드 1회\n내 돌 하나가 날아올라 지정한 위치로 내려찍습니다(모서리 구역 제외).\n착지 지점 주변의 모든 돌을 밀어냅니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                }));
            augments.Add(Make<MisdirectionAugment>("misdirection", "미스디렉션",
                "조준 시 사용 · 라운드 1회\n내 턴이 종료될 때, 지정한 내 돌 하나를 빈자리로 상대 몰래 옮깁니다(모서리 구역 제외).\n잔상을 상대 돌이 지나가거나, 숨은 돌이 부딪히거나, 다음 턴이 끝나면 들통납니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    SetInt(so, "_targetEffectTurns", 1);
                    so.FindProperty("_targetEffectId").stringValue = StoneEffects.Misdirection;
                }));
            augments.Add(Make<LevelUpAugment>("level_up", "나혼자만 레벨업",
                "내 돌로 상대 돌을 아웃시킬 때마다 그 돌의 레벨이 오릅니다(최대 Lv5).\n레벨마다 그 돌의 무게 +15% · 발사 세기 +18%.\n라운드가 끝나면 초기화됩니다.", null));
            augments.Add(Make<LateRightAugment>("late_right", "늦게 내는 권리",
                "조준 중 사용 · 라운드 1회\n내 턴을 넘깁니다. 다시 내 턴이 올 때까지 상대의 샷은 바로 실행되지 않고 예약됩니다.\n내 턴에 예약된 샷이 보이고, 내가 쏜 뒤 예약된 샷이 순서대로 실행됩니다. (예약 턴에는 액티브 사용 불가)",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                }));

            augments.Add(Make<KingsReturnAugment>("kings_return", "왕의 귀환",
                "내 샷이 상대 돌에 닿지 않으면 1중첩, 닿으면 초기화됩니다(최대 5중첩).\n중첩마다 발사 세기 +15%.\n라운드가 끝나면 초기화됩니다.", null));
            augments.Add(Make<AbsorbAugment>("absorb", "흡수",
                "조준 중 사용 · 라운드 1회\n내 돌 하나를 흡수 돌로 지정합니다(라운드 끝까지).\n내 샷 중 흡수 돌이 내 다른 돌에 닿으면 바로 흡수합니다(제한 없음).\n흡수할 때마다 무게·발사 세기 2배, 크기 1.3배.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                    so.FindProperty("_targetEffectId").stringValue = StoneEffects.Absorber;
                }));
            augments.Add(Make<PortalAugment>("portal", "포탈",
                "조준 중 사용 · 라운드 1회\n판 위 두 곳을 차례로 골라 서로 이어진 포탈 한 쌍을 엽니다(라운드 끝까지).\n어느 돌이든 한쪽 포탈에 들어가면 같은 속도로 다른 쪽 포탈에서 나옵니다.",
                so =>
                {
                    SetInt(so, "_chargesPerRound", 1);
                    so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
                    SetFloat(so, "_zoneRadius", 0.5f);
                }));

            SetObject(augments.Find(a => a.Id == "mirror"), "_crack", UiFactory.LoadSprite(CrackSpritePath));
            SetEnum(augments.Find(a => a.Id == "meteor_jam"), "_target", (int)AugmentTarget.OwnStoneAndPoint);
            SetEnum(augments.Find(a => a.Id == "misdirection"), "_target", (int)AugmentTarget.OwnStoneAndPoint);
            SetEnum(augments.Find(a => a.Id == "misdirection"), "_window", (int)AugmentWindow.TurnEnd);
            SetObject(augments.Find(a => a.Id == "iron_heart"), "_auraMaterial", GoldFlameMaterial());
            SetObject(augments.Find(a => a.Id == "ignite_pass"), "_trailMaterial", TrailMaterial());
            SetObject(augments.Find(a => a.Id == "in_the_zone"), "_look._material", TrailMaterial());
            SetEnum(augments.Find(a => a.Id == "in_the_zone"), "_target", (int)AugmentTarget.OwnStone);
            SetEnum(augments.Find(a => a.Id == "domain"), "_target", (int)AugmentTarget.Point);
            SetObject(augments.Find(a => a.Id == "domain"), "_circle", UiFactory.LoadWorldSprite(ZoneSpritePath));
            SetEnum(augments.Find(a => a.Id == "portal"), "_target", (int)AugmentTarget.TwoPoints);
            SetEnum(augments.Find(a => a.Id == "absorb"), "_target", (int)AugmentTarget.OwnStone);
            SetObject(augments.Find(a => a.Id == "absorb"), "_markSprite", UiFactory.LoadWorldSprite(PortalSpritePath));
            if (AssetImporter.GetAtPath(PortalSpritePath) != null)
                SetObject(augments.Find(a => a.Id == "portal"), "_sprite", UiFactory.LoadWorldSprite(PortalSpritePath));
            // Who can be targeted is a rule, not a tuning number: applied on every build.
            SetEnum(augments.Find(a => a.Id == "freeze"), "_target", (int)AugmentTarget.AnyStone);
            // Icons come from tools/art/slice_icons.py: Art/Icons/icon_<id>.png. A missing one falls back to the name.
            foreach (var augment in augments)
            {
                string iconPath = $"{IconFolder}/icon_{augment.Id}.png";
                if (AssetImporter.GetAtPath(iconPath) != null) SetObject(augment, "_icon", UiFactory.LoadSprite(iconPath));
            }

            var library = AssetDatabase.LoadAssetAtPath<AugmentLibrary>(LibraryPath);
            if (library == null)
            {
                library = ScriptableObject.CreateInstance<AugmentLibrary>();
                AssetDatabase.CreateAsset(library, LibraryPath);
            }
            var libSo = new SerializedObject(library);
            var list = libSo.FindProperty("_augments");
            list.arraySize = augments.Count;
            for (int i = 0; i < augments.Count; i++) list.GetArrayElementAtIndex(i).objectReferenceValue = augments[i];
            libSo.ApplyModifiedPropertiesWithoutUndo();

            // Fails loudly here if a definition is inconsistent, instead of at match start.
            library.ToCatalog();

            AssetDatabase.SaveAssets();
            Debug.Log($"[AugmentAssetBuilder] {augments.Count} augments in {LibraryPath}");
        }

        private static T Make<T>(string id, string displayName, string description, System.Action<SerializedObject> configure)
            where T : Augment
        {
            string path = $"{Folder}/{id}.asset";
            // An augment that moved to its own class: replace the old asset (the library is rebuilt below).
            var existing = AssetDatabase.LoadAssetAtPath<Augment>(path);
            if (existing != null && !(existing is T)) AssetDatabase.DeleteAsset(path);
            var asset = AssetDatabase.LoadAssetAtPath<T>(path);
            bool created = asset == null;
            if (created)
            {
                asset = ScriptableObject.CreateInstance<T>();
                AssetDatabase.CreateAsset(asset, path);
            }

            var so = new SerializedObject(asset);
            so.FindProperty("_id").stringValue = id;
            so.FindProperty("_displayName").stringValue = displayName;
            so.FindProperty("_description").stringValue = description;
            // Tuning numbers are only seeded on creation so later edits in the inspector survive a rebuild.
            if (created) configure?.Invoke(so);
            so.ApplyModifiedPropertiesWithoutUndo();
            return asset;
        }

        private static void ConfigureTurnEffect(SerializedObject so, AugmentTurnEffect effect)
        {
            SetInt(so, "_chargesPerRound", 1);
            so.FindProperty("_window").enumValueIndex = (int)AugmentWindow.Aim;
            so.FindProperty("_target").enumValueIndex = (int)AugmentTarget.None;
            so.FindProperty("_turnEffect").enumValueIndex = (int)effect;
        }

        public const string FlameMaterialPath = "Assets/_Project/Art/Effects/FlameParticle.mat";
        private const string FlameTexturePath = "Assets/_Project/Art/Effects/effect_flame.png";
        private const string ZoneSpritePath = "Assets/_Project/Art/Effects/effect_zone.png";
        private const string PortalSpritePath = "Assets/_Project/Art/Effects/effect_portal.png";
        private const string CrackSpritePath = "Assets/_Project/Art/Effects/effect_crack.png";
        private const string IconFolder = "Assets/_Project/Art/Icons";
        // URP 2D unlit sprite shader: referenced by an asset, so it ships in builds (Shader.Find at runtime would not).
        private const string ParticleShader = "Universal Render Pipeline/2D/Sprite-Unlit-Default";

        private const string TrailMaterialPath = "Assets/_Project/Art/Effects/TrailGlow.mat";

        /// <summary>Untextured sprite material: trails tint it through their colour gradient.</summary>
        private static Material TrailMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(TrailMaterialPath);
            if (material != null) return material;
            material = new Material(Shader.Find(ParticleShader));
            AssetDatabase.CreateAsset(material, TrailMaterialPath);
            return material;
        }

        private const string GoldFlameMaterialPath = "Assets/_Project/Art/Effects/GoldFlameParticle.mat";
        // The flame art recolored gold: tinting the orange one can only make it redder.
        private const string GoldFlameTexturePath = "Assets/_Project/Art/Effects/effect_flame_gold.png";

        /// <summary>Gold flames (철심).</summary>
        private static Material GoldFlameMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(GoldFlameMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(ParticleShader));
                AssetDatabase.CreateAsset(material, GoldFlameMaterialPath);
            }
            material.color = Color.white;
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(GoldFlameTexturePath);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static Material FlameMaterial()
        {
            var material = AssetDatabase.LoadAssetAtPath<Material>(FlameMaterialPath);
            if (material == null)
            {
                material = new Material(Shader.Find(ParticleShader));
                AssetDatabase.CreateAsset(material, FlameMaterialPath);
            }
            material.mainTexture = AssetDatabase.LoadAssetAtPath<Texture2D>(FlameTexturePath);
            EditorUtility.SetDirty(material);
            return material;
        }

        private static void SetEnum(Augment augment, string field, int value)
        {
            var so = new SerializedObject(augment);
            so.FindProperty(field).enumValueIndex = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetObject(Augment augment, string field, Object value)
        {
            var so = new SerializedObject(augment);
            so.FindProperty(field).objectReferenceValue = value;
            so.ApplyModifiedPropertiesWithoutUndo();
        }

        private static void SetFloat(SerializedObject so, string name, float value) => so.FindProperty(name).floatValue = value;

        private static void SetInt(SerializedObject so, string name, int value) => so.FindProperty(name).intValue = value;
    }
}
