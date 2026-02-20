// 注意：这个文件是由用户自己编写的，放在 fightclass 文件夹下，比如 MyFightClass.cs

using System;
using System.Windows.Forms;
using System.Threading;

//using WoWFarmBot;
namespace WoWFarmBot  // 添加这行
{
    // 必须实现 ICombatModule 接口
    public class MyFightClass : ICombatModule
    {
        // 👇 关键：接收 Form1 的实例
        private readonly Form1 _form;

        // 构造函数中传入 Form1 的 this

        public MyFightClass(Form1 form)
        {
            _form = form;
        }

        // 实现战斗逻辑
        public void CombatRotation()
        {
            try
            {
                if (GameState.InFight)
                {

                    if (GameState.MeIsCasting)
                    {
                        Thread.Sleep(300);
                        return;
                    }


                    if (GameState.TargetHeaLAble)
                    {
                        _form.BackPressKey(System.Windows.Forms.Keys.D1); // 放技能1
                        Thread.Sleep(GameState.GCD);
                        if (GameState.MeHealth >= 0.7f && GameState.MeMana < 0.6f)
                        {
                            //使用生命分流，按键·
                            _form.BackPressKey(Keys.Oemtilde);
                            Thread.Sleep(GameState.GCD);
                        }
                        return;
                    }


                    if (GameState.TargetAttackAble)
                    {
                        if (GameState.SSCastOrder.Contains("xianji"))
                        {
                            _form.BackPressKey(System.Windows.Forms.Keys.D8); 
                            Thread.Sleep(GameState.GCD);
                        }
                        else
                        {
                                  if (GameState.SSCastOrder.Contains("linghunzhihuo"))
                                {
                                    _form.BackPressKey(System.Windows.Forms.Keys.D6); // 放技能6
                                    Thread.Sleep(GameState.GCD);
                                }
                            else
                            {
                                if (GameState.SSCastOrder.Contains("shaojin"))
                                {
                                    _form.BackPressKey(System.Windows.Forms.Keys.D5); // 放技能5
                                    Thread.Sleep(GameState.GCD);
                                }
                                else
                                {
                                    if (GameState.MeHealth >= 0.7f && GameState.MeMana < 0.5f)
                                    {
                                        //使用生命分流，按键·
                                        _form.BackPressKey(Keys.Oemtilde);
                                        Thread.Sleep(GameState.GCD);
                                    }
                                    if (GameState.SSCastOrder.Contains("fushishu"))
                                    {
                                        _form.BackPressKey(System.Windows.Forms.Keys.D4); // 放技能4
                                        Thread.Sleep(GameState.GCD);
                                    }


                                    if (GameState.SSCastOrder.Contains("tongkuzuzhou"))
                                    {
                                        _form.BackPressKey(System.Windows.Forms.Keys.D3); // 
                                        Thread.Sleep(GameState.GCD);
                                    }


                                    if (GameState.MeHealth < 0.5 && GameState.MeMana > 0.2)
                                    {
                                        _form.BackPressKey(System.Windows.Forms.Keys.D7); // 放技能7,吸取生命
                                        Thread.Sleep(GameState.GCD);
                                        return;
                                    }
                                    if (GameState.SSCastOrder.Contains("shengminfenliu"))
                                    {
                                        //使用生命分流，按键·
                                        _form.BackPressKey(Keys.Oemtilde);
                                        Thread.Sleep(GameState.GCD);
                                    }
                                    if (GameState.MeHealth >= 0.7f && GameState.MeMana < 0.6f)
                                    {
                                        //使用生命分流，按键·
                                        _form.BackPressKey(Keys.Oemtilde);
                                        Thread.Sleep(GameState.GCD);
                                    }
                                    if (GameState.SSCastOrder.Contains("anyingjian") && GameState.SSCastOrder.Count == 1)
                                    {
                                        _form.BackPressKey(System.Windows.Forms.Keys.D2); // 放技能2
                                        Thread.Sleep(GameState.GCD);
                                    }
                                    if (GameState.MeHealth >= 0.7f && GameState.MeMana < 0.6f)
                                    {
                                        //使用生命分流，按键·
                                        _form.BackPressKey(Keys.Oemtilde);
                                        Thread.Sleep(GameState.GCD);
                                    }
                                }
                            }
                          
                          
                        }

                    }
                }
                // 现在你可以访问 Form1 的所有公开/内部成员了
                else
                {

                    if (GameState.SSCastOrder.Contains("shengminfenliu") && GameState.MeHealth > 0.9)
                    {
                        _form.BackPressKey(System.Windows.Forms.Keys.Oemtilde); // 放技能~
                        Thread.Sleep(GameState.GCD);
                    }

                    //   GameState.TargetDistance1 = 60;
                    //  Logger.AddLog("不在战斗中，TargetDistance1：" + GameState.TargetDistance1);
                    // _form.BackPressKey(System.Windows.Forms.Keys.D5); // 放技能5
                    //  Thread.Sleep(GameState.GCD);
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog("CombatRotation 异常:"+ ex.Message);
            }
        }
    }
}

/*
 * 
 * 
 *  try
                    {
                        bool targetExists = false;
                        lock (_stateLock)
                        {
                            targetExists = GameState.TargetAttackAble || GameState.TargetHeaLAble;
                        }

                        if (targetExists)
                        {
                            // 裁剪出目标生命值区域
                            using (Bitmap targetHealthRegion = CropImage(screenshot, targethelthRect))
                            {
                                string targetHealthText = RecognizeText(targetHealthRegion);
                                float targetHealthPercent = ParseHealthPercentage(targetHealthText);
                                targetHealthPercent = ValidatePercentage(targetHealthPercent);

                                // 线程安全地更新目标相关状态
                                lock (_stateLock)
                                {
                                    if (targetHealthPercent >= 0f && targetHealthPercent <= 1f)
                                    {
                                        GameState.TargetHealth = targetHealthPercent;
                                    }
                                }
                            }

                            // 6. 裁剪出目标debuff区域（WA打地鼠功能）
                            bool targetAttackAble = false;
                            lock (_stateLock)
                            {
                                targetAttackAble = GameState.TargetAttackAble;
                            }

                            if (targetAttackAble)
                            {
                                // 检测各种Debuff图标颜色
                                int jianColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1169, 955); // 暗影箭
                                int guiColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1199, 954);  // 鬼影缠身
                                int wuColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1268, 954);   // 痛苦无常
                                int zuColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1357, 958);   // 痛苦诅咒
                                int fuColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1398, 954);   // 腐蚀术
                                int fenColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1516, 995);  // 生命分流
                                int kuaifuColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1407, 998); // 奎扎尔
                                int xiColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1136, 954);   // 吸取灵魂

                                List<string> castOrder = new List<string>();

                                // 根据颜色判断Debuff状态并构建施法顺序
                                if (jianColor == 16121343) castOrder.Add("anyingjian");
                                if (guiColor == 16187135) castOrder.Add("guiyinchanshen");
                                if (wuColor == 16187135) castOrder.Add("tongkuwuchang");
                                if (zuColor == 14154239) castOrder.Add("tongkuzuzhou");
                                if (fuColor == 16252671) castOrder.Add("fushishu");
                                if (fenColor == 657930) castOrder.Add("shengminfenliu");
                                if (kuaifuColor == 4456226) castOrder.Add("kuaizhao");
                                if (xiColor == 15134447) castOrder.Add("xiqulinghun");

                                lock (_stateLock)
                                {
                                    GameState.SSCastOrder.Clear();
                                    GameState.SSCastOrder.AddRange(castOrder);
                                }
                            }
                            else
                            {
                                // 非攻击状态下只检测生命分流
                                lock (_stateLock)
                                {
                                    List<string> castOrder = new List<string>();
                                    int fenColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1516, 995);
                                    if (fenColor == 657930)
                                    {
                                        castOrder.Add("shengminfenliu");
                                    }
                                    GameState.SSCastOrder.Clear();
                                    GameState.SSCastOrder = castOrder;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.AddLog($"SS打地鼠识别失败: {ex.Message}\n{ex.StackTrace}");
                    }
 * */