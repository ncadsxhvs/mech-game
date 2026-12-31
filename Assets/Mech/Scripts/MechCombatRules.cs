using UnityEngine;

namespace Mech
{
    /// <summary>
    /// Every number that decides what a hit does, in one file to tune: damage grades, type matchups, the
    /// knockdown gauge, time down, the stagger and the hit jolt.
    /// The game reads them from the asset at Assets/Mech/Resources/MechCombatRules.asset; edit it in the
    /// Inspector, even while the game runs in the editor.
    /// 所有判定参数集中在这一个配置文件里:伤害判定、类型克制、倒地值、倒地时间、硬直和重击震屏。
    /// 在 Inspector 里修改 Assets/Mech/Resources/MechCombatRules.asset 即可,编辑器里运行游戏时改也立刻生效。
    /// </summary>
    [CreateAssetMenu(menuName = "Mech/Combat Rules", fileName = "MechCombatRules")]
    public sealed class MechCombatRules : ScriptableObject
    {
        /// <summary>Where the asset sits under a Resources folder.</summary>
        public const string ResourcePath = "MechCombatRules";

        [Header("伤害判定 Damage grades")]
        [Tooltip("命中:伤害倍率的最小值和最大值。Hit: lowest and highest damage scale.")]
        public Vector2 hitRange = new Vector2(0.85f, 0.95f);
        [Tooltip("重击:伤害倍率的最小值和最大值。Heavy hit: lowest and highest damage scale.")]
        public Vector2 heavyRange = new Vector2(0.95f, 1.10f);
        [Tooltip("致命一击:伤害倍率的最小值和最大值。Fatal hit: lowest and highest damage scale.")]
        public Vector2 fatalRange = new Vector2(1.75f, 2.00f);
        [Tooltip("从正后方左右多少度以内算命中背面,背面一定是致命一击。" +
                 "A hit within this many degrees of straight behind is from the back, and always fatal.")]
        [Range(0f, 180f)] public float backDegrees = 60f;
        [Tooltip("子弹打在机体中心这个比例(半宽、半高)以内算重击,以外算命中。" +
                 "A shot within this fraction of the body's half width and height from its middle is heavy.")]
        [Range(0f, 1f)] public float coreFraction = 0.5f;
        [Tooltip("近战、爆炸和必杀技这类不分位置的攻击,判定为重击的概率,其余为命中。" +
                 "Chance that a hit with no exact point (blade, blast, special move) is heavy rather than plain.")]
        [Range(0f, 1f)] public float heavyChance = 0.5f;

        [Header("类型克制 Type matchups")]
        [Tooltip("克制对方时的伤害倍率。Damage scale when the attacker's type beats the victim's.")]
        public float advantageMultiplier = 1.25f;
        [Tooltip("被对方克制时的伤害倍率。Damage scale when the victim's type beats the attacker's.")]
        public float disadvantageMultiplier = 0.8f;

        [Header("倒地值 Knockdown gauge")]
        [Tooltip("倒地值积累到这个数就倒地,所有角色相同。The gauge a unit falls at, the same for everyone.")]
        public float toppleLimit = 1f;
        [Tooltip("近战型角色用近战武器每次造成伤害加的倒地值。" +
                 "What each hit of a melee character's close combat weapon adds.")]
        public float meleeWeaponTopple = 0.2f;
        [Tooltip("射击型角色的狙击枪每次造成伤害加的倒地值。What each hit of a shooter's sniper adds.")]
        public float sniperTopple = 0.25f;
        [Tooltip("这么多秒没有加倒地值的命中,倒地值清零。The gauge empties after this long without a marking hit.")]
        public float toppleMemorySeconds = 4f;

        [Header("倒地 Knocked down")]
        [Tooltip("倒地多少秒,包括倒下和起身的动作。How long a unit stays down, falling and getting up included.")]
        public float downSeconds = 2.5f;
        [Tooltip("从倒地那一刻起多少秒内无敌,比倒地时间长,起身后还有一小段无敌。" +
                 "How long nothing can hurt a unit, from the moment it falls; longer than the time down.")]
        public float invulnerableSeconds = 3f;

        [Header("硬直 Stagger")]
        [Tooltip("每次受到近战攻击硬直多少秒。不累加:再次受到近战攻击会重新计时。硬直期间原地不能移动、跳跃和攻击," +
                 "只能用道具和必杀技。How long each melee hit holds a mech. It does not add up: another hit starts " +
                 "the time again. Held, it cannot move, jump or attack; only the item and the special move work.")]
        public float staggerSeconds = 0.4f;

        [Header("换武器 Weapon swap")]
        [Tooltip("换武器的动作多少秒:手伸到背后,一半时换到新武器,再拿回前面。期间不能攻击。" +
                 "How long a weapon swap takes: the hand reaches to the back, takes the new weapon halfway, and " +
                 "brings it round. Nothing can be fired or swung meanwhile.")]
        public float swapSeconds = 0.4f;

        [Header("抬枪 Gun raise")]
        [Tooltip("这些武器开火前要先抬手,填武器 ID。枪平时垂在身侧;手臂已经举着(刚开过枪)时不用再抬。" +
                 "Weapons that raise the arm before the shot leaves, by weapon ID. Guns hang at the side; an arm " +
                 "still up from the last shot fires at once.")]
        public string[] raiseWeapons = { "gun.sniper", "gun.bazooka", "gun.beam" };
        [Tooltip("抬手要多少秒,抬到位的那一刻射出。期间被硬直或换武器会取消这一枪。" +
                 "How long the raise takes; the shot leaves as the arm arrives. A stagger or a swap during it " +
                 "calls the shot off.")]
        public float raiseSeconds = 0.2f;
        [Tooltip("开枪后手臂保持举起多少秒,之后慢慢垂下。How long the arm stays up after a shot before it hangs again.")]
        public float aimHoldSeconds = 0.6f;

        /// <summary>Whether this weapon raises the arm before it fires from the hang.</summary>
        public bool Raises(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId) || raiseWeapons == null || raiseSeconds <= 0f) return false;
            return System.Array.IndexOf(raiseWeapons, weaponId) >= 0;
        }

        [Header("重击震屏 Hit jolt")]
        [Tooltip("被这些武器打中时,被打中的玩家屏幕震动一下。填武器 ID。" +
                 "Weapons whose hits jolt the screen of the player who is hit, by weapon ID.")]
        public string[] joltWeapons = { "gun.sniper", "gun.bazooka" };
        [Tooltip("震屏持续多少秒,期间其他震动不叠加。How long the jolt lasts; no other shake starts while it plays.")]
        public float joltSeconds = 0.1f;
        [Tooltip("震屏的幅度,单位是米。How far the view jumps, in metres.")]
        public float joltAmplitude = 0.4f;

        /// <summary>Whether hits by this weapon jolt the screen of the player who is hit.</summary>
        public bool Jolts(string weaponId)
        {
            if (string.IsNullOrEmpty(weaponId) || joltWeapons == null) return false;
            return System.Array.IndexOf(joltWeapons, weaponId) >= 0;
        }

        static MechCombatRules s_current;

        /// <summary>The rules in force: the asset, or the defaults above when there is none.</summary>
        public static MechCombatRules Current
        {
            get
            {
                if (s_current == null) s_current = Load();
                return s_current;
            }
        }

        /// <summary>Reads the rules from the asset again, or falls back to the defaults when there is none.</summary>
        public static MechCombatRules Load()
        {
            var asset = Resources.Load<MechCombatRules>(ResourcePath);
            return asset != null ? asset : CreateInstance<MechCombatRules>();
        }

        /// <summary>Goes back to the asset.</summary>
        public static void UseAsset() => Use(null);

        /// <summary>
        /// Puts other rules in force, such as a copy with changed numbers; null goes back to the asset. A copy
        /// leaves the asset itself untouched.
        /// </summary>
        public static void Use(MechCombatRules rules) => s_current = rules;
    }
}
