using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WoWFarmBot
{
    public interface ICombatModule
    {
        // 必须实现的战斗逻辑方法
        void CombatRotation();
    }
}
