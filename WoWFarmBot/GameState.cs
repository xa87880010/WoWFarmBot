// GameState.cs
using System;
using System.Collections.Generic;

namespace WoWFarmBot
{
    /// <summary>
    /// 游戏状态管理类，用于集中管理游戏中的共享状态参数
    /// </summary>
    public static class GameState
    {
        // 战斗状态
        public static bool InFight { get; set; } = false;
        // 技能公共冷却时间（毫秒）
        public static int GCD { get; set; } = 1500;
        // 血量和魔法值
        public static float MeHealth { get; set; } = 0f;
        public static float MeMana { get; set; } = 0f;
        public static float TargetHealth { get; set; } = 0f;
        // 目标距离相关
        public static float TargetDistance { get; set; } = 100f;
        public static float TargetDistance1 { get; set; } = 100f;
        public static float TargetDistance2 { get; set; } = 100f;
        // 是否正在施法
        public static bool MeIsCasting { get; set; } = false;
        // 目标是否可攻击/是否死亡
        public static bool TargetAttackAble { get; set; } = false;

        public static bool TargetHeaLAble { get; set; } = false;
        public static bool TargetDead { get; set; } = false;
        // 角色朝向
        public static float MeDirection { get; set; } = 0f;
        // 当前选中的目标 GUID（如果需要的话）
        public static ulong CurrentTarget { get; set; } = 0;
        public static ulong LastTarget { get; set; } = 0;
        public static uint Target { get; set; } = 0;
        public static uint OldTarget { get; set; } = 0;

        public static string[] TargetDebuffName { get; set; } = { };
        public static List<string> SSCastOrder { get; set; } = new List<string>();

        public static List<string> MeBuff { get; set; } = new List<string>();

        // 锁对象，用于线程同步
        public static readonly object StateLock = new object();

        public static float Range { get; set; } = 25f;

        // 其它自定义参数可以继续添加
        // 比如：public static float Range => 25.0f;
    }
}