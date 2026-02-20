using System;
using System.Threading;
using robotManager.Helpful;
using robotManager.Products;
using wManager.Wow.Class;
using wManager.Wow.Helpers;
using wManager.Wow.ObjectManager;
using wManager.Wow.Enums;
using System.Collections.Generic;
using System.Configuration;
using System.ComponentModel;
using System.Diagnostics;
using robotManager;
using wManager.Wow;

public class main : ICustomClass
{ 
    public float Range { get { return 19.0f; } }
    //public Random _r = new Random();
    //private readonly uint _wowBase = (uint)Memory.WowMemory.Memory.GetProcess().MainModule.BaseAddress;
    public bool _isLaunched;   
	public bool _attackRepeating = false;
    public bool _autoshotRepeating;
	public bool RangeCheck;

    
    private void RangeManager() //距离判断：判断LR和怪物之间的距离，如果距离过近，则反身跑开一定距离再射击
    {
        wManager.Events.FightEvents.OnFightLoop += (unit, cancelable) =>
        {
            if (ObjectManager.Target.GetDistance < 12 && ObjectManager.Target.IsTargetingMyPet)
            {

                var xvector = (ObjectManager.Me.Position.X) - (ObjectManager.Target.Position.X);
                var yvector = (ObjectManager.Me.Position.Y) - (ObjectManager.Target.Position.Y);

                Vector3 newpos = new Vector3()
                {
                    X = ObjectManager.Me.Position.X + (float)((xvector * (15 / ObjectManager.Target.GetDistance) - xvector)),
                    Y = ObjectManager.Me.Position.Y + (float)((yvector * (15 / ObjectManager.Target.GetDistance) - yvector)),
                    Z = ObjectManager.Me.Position.Z
                };
               
                MovementManager.Go(PathFinder.FindPath(newpos), false);
                Thread.Sleep(1500);
            }
        };
    }
    
    private bool Canpoison(WoWUnit unit)
    {
        return unit.CreatureTypeTarget != "元素" && unit.CreatureTypeTarget != "机械";
    }
    public void Initialize() // 当WR开始后，初始化并载入战斗CC文件
    {
        _isLaunched = true;
        Logging.Write("10-60中文猎人CC已启动.请把宝宝食物放置在第一个背包第一格.");
        LoadSpells();
        EventsLua.AttachEventLua(LuaEventsId.LEARNED_SPELL_IN_TAB, e => EventsLua_OnEventLuaNewSpellLearned());
        Rotation();
    }

    public void Dispose() // When product stopped
    {
        _isLaunched = false;
        Logging.Write("中文猎人CC_for 60wow 已停止.");
    }

  public  void EventsLua_OnEventLuaNewSpellLearned()
    {
        SpellManager.UpdateSpellBook();
        LoadSpells();
    }
   internal void LoadSpells() 
    {
        List<string> spellNames = new List<string>
        {
            "Revive Pet","Call Pet","Mend Pet","Feed Pet","Aspect of the Hawk","Aspect of the Monkey","Hunter's Mark","Aspect of the Cheetah","Concussive Shot","Raptor Strike","Wing Clip","Serpent Sting","Arcane Shot","Auto Shot","Aimed Shot","Multi-Shot","Freezing Trap","Trueshot Aura","Rapid Fire","Concussive Shot","Feign Death","AutoShot","AutoAttack","Rapid Fire"
        };
    }

    //public Spell AutoShot = new Spell("AutoShot");
    public void ShowConfiguration() // When use click on Fight class settings
    {
        Logging.WriteError("No Hunter settings.");
    }
   
    
    
    
    #region Rotation		 
    public void Rotation()
    {
        Logging.Write("中文猎人CC_for 60wow开始.");
        while (_isLaunched)
        {
            try
            {
                if (!Products.InPause)
                {
                    if (!ObjectManager.Me.IsDeadMe && !ObjectManager.Me.IsMounted)
                    {
                        PetManager();
                        Buff();
                        Feed();
                        //UseScroll();
                        if (ObjectManager.Me.Target > 0 && ObjectManager.Target.IsAttackable)
                        {
                            Lua.LuaDoString("PetAttack();");
                        }
                        if (Fight.InFight && ObjectManager.Me.Target > 0 && ObjectManager.Target.IsAttackable)
                        {
                            RangeManager();
                            //AddMobs();
                            CombatRotation();
                        }
                    }
                }
            }
            catch (Exception e)
            {
                Logging.WriteError("Lock FC  ERROR: " + e);
            }

            Thread.Sleep(10); // Pause 10 ms to reduce the CPU usage.
        }
        Logging.Write("中文猎人CC_for 60wow停止.");
    }
    #endregion
    internal void PetManager() //宠物管理
    {
        // Toon is dead or on mount => Must do nothing
        if (!ObjectManager.Me.IsDeadMe || !ObjectManager.Me.IsMounted)
        {

            // Call Pet
            if (!ObjectManager.Pet.IsValid )
            {
                Lua.LuaDoString("CastSpellByName(\"召唤宠物\");");
                Thread.Sleep(Usefuls.Latency + 1000);
                
            }
            // Revive Pet
            if (!ObjectManager.Pet.IsValid || ObjectManager.Pet.IsDead )
            {
                Lua.LuaDoString("CastSpellByName(\"复活宠物\");");
                Thread.Sleep(Usefuls.Latency + 10000);                
               
            }                
            if (ObjectManager.Pet.IsValid && ObjectManager.Me.IsAlive && ObjectManager.Pet.HealthPercent <= 60 && ObjectManager.Me.ManaPercentage >= 20 && !ObjectManager.Me.IsCast)
            {
                Lua.LuaDoString("CastSpellByName(\"治疗宠物\");");
                Thread.Sleep(Usefuls.Latency + 3000);
                
            }

        }

    }

    internal  void Feed() //喂食宝宝，将宝宝食物放在第一个背包的前4格位置
    {
        if (ObjectManager.Target.IsDead && ObjectManager.Target.HealthPercent <= 1)
        {
            if (ObjectManager.Pet.IsAlive && !ObjectManager.Me.IsCast && !ObjectManager.Pet.HaveBuff("Feed Pet Effect"))
            {
                Lua.LuaDoString("if GetPetHappiness() < 3 then\r\n  CastSpellByName(\"喂养宠物\")\r\n  PickupContainerItem(0, 1)\r\nend  ");
                Thread.Sleep(500);
                return;                
            }
            if (ObjectManager.Pet.IsAlive && !ObjectManager.Me.IsCast && !ObjectManager.Pet.HaveBuff("Feed Pet Effect"))
            {
                Lua.LuaDoString("if GetPetHappiness() < 3 then\r\n  CastSpellByName(\"喂养宠物\")\r\n  PickupContainerItem(0, 2)\r\nend  ");
                Thread.Sleep(500);
                return;
            }
            if (ObjectManager.Pet.IsAlive && !ObjectManager.Me.IsCast && !ObjectManager.Pet.HaveBuff("Feed Pet Effect"))
            {
                Lua.LuaDoString("if GetPetHappiness() < 3 then\r\n  CastSpellByName(\"喂养宠物\")\r\n  PickupContainerItem(0, 3)\r\nend  ");
                Thread.Sleep(500);
                return;
            }
            if (ObjectManager.Pet.IsAlive && !ObjectManager.Me.IsCast && !ObjectManager.Pet.HaveBuff("Feed Pet Effect"))
            {
                Lua.LuaDoString("if GetPetHappiness() < 3 then\r\n  CastSpellByName(\"喂养宠物\")\r\n  PickupContainerItem(0, 4)\r\nend  ");
                Thread.Sleep(500);
                return;
            }
        }
    }

    internal void Buff() //Buff
    {
         //Aspect of the Hawk雄鹰守护
        if (SpellManager.KnowSpell("Aspect of the Cheetah") && !ObjectManager.Me.HaveBuff("Aspect of the Cheetah") && !Fight.InFight)
        {
            Lua.LuaDoString("CastSpellByName(\"猎豹守护\");");
            Logging.WriteFight("猎豹守护");
        } 
        if (SpellManager.KnowSpell("Trueshot Aura") && !ObjectManager.Me.HaveBuff("Trueshot Aura")) 
        {
            Lua.LuaDoString("CastSpellByName(\"强击光环\");");
            Logging.WriteFight("强击光环");
        }
        // Aspect of the Monkey灵猴守护
        /* if (SpellManager.KnowSpell("Aspect of the Monkey") && !ObjectManager.Me.HaveBuff("Aspect of the Monkey") && !Fight.InFight)
        {
            Lua.LuaDoString("CastSpellByName(\"灵猴守护\");");
            Logging.WriteFight("灵猴守护");
        }  */
        
    }

    
    #region //输出循环
    internal void CombatRotation() 
    {
        
        // auto tag avoid 
        if (Lua.LuaDoString<bool>(@"return (UnitIsTapped(""target"")) and (not UnitIsTappedByPlayer(""target""));")) //如果怪物是别人的，则不攻击
        {
            Fight.StopFight();
            Lua.LuaDoString("ClearTarget();");
            Thread.Sleep(400);
        }
        if (Fight.InFight && SpellManager.KnowSpell("Aspect of the Hawk") && !ObjectManager.Me.HaveBuff("Aspect of the Hawk"))
        {
            Lua.LuaDoString("CastSpellByName(\"雄鹰守护\");");
            Logging.WriteFight("雄鹰守护");
            Thread.Sleep(1500);
            
        }
		       
        if (ObjectManager.Pet.IsValid && ObjectManager.Me.HealthPercent <= 50 && SpellManager.KnowSpell("Deterrence") && SpellManager.SpellUsable("Deterrence"))
        {
            Lua.LuaDoString("CastSpellByName(\"威慑\")");
            Logging.WriteFight("威慑");
            Thread.Sleep(Usefuls.Latency + 1300);
            return;
        }

        

        // Hunter's Mark:
        if (SpellManager.KnowSpell("Hunter's Mark") && !ObjectManager.Target.HaveBuff("Hunter's Mark") && ObjectManager.Target.GetDistance > 12 && ObjectManager.Pet.IsAlive)
        {
            Lua.LuaDoString("CastSpellByName(\"猎人印记\")");
            Lua.LuaDoString("PetAttack();");
            Thread.Sleep(Usefuls.Latency);            
            Logging.WriteFight("猎人印记");
            //Thread.Sleep(Usefuls.Latency  + 1500);           
        }
		if (SpellManager.KnowSpell("Rapid Fire") && SpellManager.SpellUsable("Rapid Fire") && !ObjectManager.Me.HaveBuff("Rapid Fire"))
        {
            Lua.LuaDoString("CastSpellByName(\"急速射击\");");
            Logging.WriteFight("急速射击");
            Thread.Sleep(Usefuls.Latency);
            
        }
        if (SpellManager.KnowSpell("Serpent Sting") && !ObjectManager.Target.HaveBuff("Serpent Sting") && ObjectManager.Target.GetDistance < 21 && ObjectManager.Target.GetDistance > 12 && ObjectManager.Target.HealthPercent >= 40 && ObjectManager.Me.ManaPercentage > 15 && Canpoison(ObjectManager.Me.TargetObject))
        {
            //Lua.LuaDoString("PetAttack();");
            Lua.LuaDoString("CastSpellByName(\"毒蛇钉刺\")");
            Logging.WriteFight("毒蛇钉刺");
            Thread.Sleep(Usefuls.Latency + 1500);

        }

        if (SpellManager.KnowSpell("Arcane Shot") && ObjectManager.Target.GetDistance < 21 && ObjectManager.Me.ManaPercentage >= 50 && SpellManager.SpellUsable("Arcane Shot") && ObjectManager.Target.HealthPercent >= 10)
        {

            Lua.LuaDoString("CastSpellByName(\"奥术射击\")");
            Logging.WriteFight("奥术射击");
            Thread.Sleep(Usefuls.Latency + 1500);
        }

        

        if (SpellManager.KnowSpell("Aimed Shot") && ObjectManager.Target.HealthPercent >= 70 && ObjectManager.Target.GetDistance > 12 && ObjectManager.Me.ManaPercentage > 15)
        {
            
			Lua.LuaDoString("CastSpellByName(\"瞄准射击\")");
            Logging.WriteFight("瞄准射击");
            Thread.Sleep(Usefuls.Latency + 1500);
            
        }
        //Auto Shot
        if (ObjectManager.Target.GetDistance > 12 && ObjectManager.Target.GetDistance <= 20 && !AutoShoting())
        {
            //Interact.InteractGameObject(_currentTarget);
            //_attackRepeating = true;
			Lua.LuaDoString("CastSpellByName(\"自动射击\")");
            Logging.WriteFight("自动射击");            
            Thread.Sleep(Usefuls.Latency);            
            
        }


        

        //if (SpellManager.KnowSpell("Multi-Shot") && ObjectManager.Target.GetDistance < 21 && ObjectManager.Me.ManaPercentage >= 50 && ObjectManager.Target.GetDistance > 12 && SpellManager.SpellUsable("Multi-Shot"))
        //{
        //    Lua.LuaDoString("CastSpellByName(\"多重射击\")");
        //    Logging.WriteFight("多重射击");
        //    Thread.Sleep(Usefuls.Latency + 1500);
            
        //}

        if (SpellManager.KnowSpell("Raptor Strike") && SpellManager.SpellUsable("Raptor Strike") && ObjectManager.Target.GetDistance < 9)
        {
            _attackRepeating = true;
            Lua.LuaDoString("CastSpellByName(\"猛禽一击\")");
            Logging.WriteFight("猛禽一击");
            Thread.Sleep(Usefuls.Latency + 1500);           
            return;
        }
    }
    #endregion

	public bool AutoShoting()
    {
        return Lua.LuaDoString<bool>("return IsAutoRepeatAction(" + (SpellManager.GetSpellSlotId(SpellListManager.SpellIdByName("Auto Shot")) + 1) + ")");
    }
	}