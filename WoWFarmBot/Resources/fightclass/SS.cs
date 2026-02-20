using System;
using System.Threading;
using System.Windows.Forms;
namespace WoWFarmBot
{
    partial class Form1
    {
        internal void CombatRotation()
        {
            // 创建本地副本用于计算和判断
            float mehelth, meMana, targethelth, targetdistance;
            bool targetAttackAble, targetDead;
            string[] targetdebuffCopy;

            lock (_stateLock)
            {
                mehelth = ValidatePercentage(_Mehelth);
                meMana = ValidatePercentage(_MeMana);
                targethelth = ValidatePercentage(_Targethelth);
                targetAttackAble = _targetAttackAble;
                targetDead = _targetDead;
                targetdistance = _Targetdistance;
                targetdebuffCopy = _targetdebuff;
            }

            if (targetDead)
            {
                lock (_stateLock)
                {
                    _targetdebuff = new string[0];
                    _Targethelth = 0;
                    _Targetdistance = 103;
                    _targetDead = false;
                }
                BackPressKey(Keys.D0);
                return;
            }

            if (targethelth <= 0.05f || !targetAttackAble || targetdistance > _Range)
            {
                return;
            }

            //增加_Targethelth判断条件

            // auto tag avoid目标代码，目前无法实现
            /*
            if (Conditions.InGameAndConnectedAndAliveAndProductStartedNotInPause && Fight.InFight)
            {
                if (Lua.LuaDoString<bool>(@"return (UnitIsTapped(""target"")) and (not UnitIsTappedByPlayer(""target""));"))
                {
                    Fight.StopFight();
                    Lua.LuaDoString("ClearTarget();");
                    System.Threading.Thread.Sleep(400);
                }
            }

            //if one or more mobs on us and we're fairly healthly, target & pet attack
            if (EnemiesAttackingMeCount() >= 1 && ObjectManager.Me.HealthPercent <= 60 && ObjectManager.Pet.IsAlive)
            {
                //Target closest enemy attacking us
                var closestEnemy = ObjectManager.GetWoWUnitHostile().Where(e => e.IsAttackable && e.IsTargetingMe).OrderBy(e => e.GetDistance2D).FirstOrDefault();
                if (closestEnemy != null)
                {
                    Logging.Write("Targeting closest enemy, lets see what happens");
                    Interact.InteractGameObject(closestEnemy.GetBaseAddress);
                    System.Threading.Thread.Sleep(400);
                    Lua.LuaDoString("PetAttack();");
                    System.Threading.Thread.Sleep(700);
                }
            }

            */
            // 使用治疗石头，无法实现
            /*

            if (ItemsManager.GetItemCountByIdLUA(5512) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(5512) > 0))
            {
                ItemsManager.UseItem(5511);
                Thread.Sleep(Usefuls.Latency + 100);
            }

            if (ItemsManager.GetItemCountByIdLUA(19007) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(19007) > 0))
            {
                ItemsManager.UseItem(19007);
                Thread.Sleep(Usefuls.Latency + 100);
            }

            if (ItemsManager.GetItemCountByIdLUA(5509) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(5512) > 0))
            {
                ItemsManager.UseItem(5509);
                Thread.Sleep(Usefuls.Latency + 100);
            }

            if (ItemsManager.GetItemCountByIdLUA(5510) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(5512) > 0))
            {
                ItemsManager.UseItem(5510);
                Thread.Sleep(Usefuls.Latency + 100);
            }

            if (ItemsManager.GetItemCountByIdLUA(9421) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(5512) > 0))
            {
                ItemsManager.UseItem(9421);
                Thread.Sleep(Usefuls.Latency + 100);
            }
                        if (ItemsManager.GetItemCountByIdLUA(22103) > 0 && ObjectManager.Me.HealthPercent <= 50 && !(wManager.Wow.Helpers.Bag.GetContainerItemCooldown(22103) > 0))
            {
                ItemsManager.UseItem(22103);
                Thread.Sleep(Usefuls.Latency + 100);
            }
            //极效治疗石
            */


            //宝宝加血
            /*
            if (Sacrifice.KnownSpell && ObjectManager.Pet.IsValid && ObjectManager.Me.IsAlive && ObjectManager.Pet.HealthPercent <= 15)
            {
                Sacrifice.Launch();
                Thread.Sleep(Usefuls.Latency);
                Usefuls.WaitIsCasting();

            }
            if (Sacrifice.KnownSpell && ObjectManager.Pet.IsValid && ObjectManager.Me.IsAlive && ObjectManager.Me.HealthPercent <= 25)
            {
                Sacrifice.Launch();
                Thread.Sleep(Usefuls.Latency);
                Usefuls.WaitIsCasting();

            }

            */

            // 生命分流



            {
                // 生命通道

            }




            if (mehelth >= 0.7f && meMana < 0.6f)
            {
                //使用生命分流，按键·
                BackPressKey(Keys.Oemtilde);
                Thread.Sleep(GCD);

            }

            if (targethelth >= 0.4f && meMana > 0.15f)
            {

                if (targetdebuffCopy.Contains("tongkuzuzhou"))
                {

                    //当生命全满时，判断为新怪，重置冷却时间。
                    // DateTime _TongKuTime = DateTime.MinValue; // 初始化为最小值，确保第一次能执行
                    // DateTime _FuShiTime = DateTime.MinValue;
                }
                else
                {


                    //痛苦诅咒
                    if (checkBox3.Checked)
                    {
                        bool tb = _r.Next(2) == 0;  // 50% 几率为 true

                        if (tb)
                        {
                            BackPressKey(Keys.S);
                        }
                        else
                        {
                            BackPressKey(Keys.W);
                        }
                    }

                    BackPressKey(Keys.D3);
                    Thread.Sleep(GCD);
                }

                // TongKuZuZhou();

            }

            if (targethelth >= 0.4f && meMana > 0.15f)
            {

                if (targetdebuffCopy.Contains("fushishu"))
                {


                }
                else
                {
                    BackPressKey(Keys.D4);
                    Thread.Sleep(GCD);
                }
                //  FuShiShu();
                // 腐蚀术,按键4
                // BackPressKey(Keys.D4);
                // Thread.Sleep(GCD);
            }

            if (targethelth >= 0.4f && meMana > 0.15f)
            {
                // 生命虹吸

            }

            if (targethelth >= 0.4f && meMana > 0.15f)
            {
                // 献祭

            }

            {
                // 吸取灵魂

            }

            if (meMana > 0.1f && mehelth >= 0.1f && targethelth >= 0.1f)
            {
                //使用生命吸取技能并等待5秒，按键2

                BackPressKey(Keys.D2);
                Thread.Sleep(GCD);

                //等待施法结束
                bool isCastingCopy;
                lock (_stateLock)
                {
                    isCastingCopy = _IsCasting;
                }

                while (isCastingCopy)
                {
                    Thread.Sleep(100);
                    lock (_stateLock)
                    {
                        isCastingCopy = _IsCasting;
                    }
                }

            }

            if (meMana > 0.2f && mehelth <= 0.2f)
            {
                // 死亡缠绕

            }

            if (mehelth >= 0.7f && meMana < 0.6f)
            {
                //使用生命分流，按键·
                BackPressKey(Keys.Oemtilde);
                Thread.Sleep(GCD);

            }


            //顺发暗影箭
            /*
            if (!SummonVoid.KnownSpell && ObjectManager.Target.GetDistance < 25 && !Immolate.KnownSpell)
            {
                ShadowBolt.Launch(); // 暗影箭
                Thread.Sleep(Usefuls.Latency + 1000);
            }
            if (ObjectManager.Me.HaveBuff("Shadow Trance"))
            {
                ShadowBolt.Launch(); // 暗影箭
                Thread.Sleep(Usefuls.Latency + 1000);
            }

            */

            //shoot
            if ((_Mehelth >= 0.5f && _Mehelth <= 0.95f)
                //   && ObjectManager.Pet.HealthPercent >= 30
                && _Targethelth >= 0.2f
                //  && (ObjectManager.Target.HaveBuff("Curse of Agony"))
                )
            {
                BackPressKey(Keys.Oemplus);
                //使用射击，按键=                                


                return;
            }

        }
    }
}