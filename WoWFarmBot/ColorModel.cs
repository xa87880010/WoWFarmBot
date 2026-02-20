using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace WoWFarmBot
{
    public class ColorModel
    {
        /// <summary>
        /// 颜色起始范围 颜色格式 RRGGBB 或者#RRGGBB
        /// </summary>
        public string StartColor { get; set; }

        /// <summary>
        /// 颜色结束范围 颜色格式 RRGGBB 或者#RRGGBB
        /// </summary>
        public string EndColor { get; set; }

        /// <summary>
        ///  0普通模式取合集,1反色模式取合集,2普通模式取交集,3反色模式取交集
        /// </summary>
        public int Type { get; set; }
    }
}
