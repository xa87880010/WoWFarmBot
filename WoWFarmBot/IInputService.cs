using System.Windows.Forms;

namespace WoWFarmBot
{
    /// <summary>
    /// 按键输入服务接口（可自定义实现，比如模拟按键、记录按键、Mock测试等）
    /// </summary>
    public interface IInputService
    {
        void PressKey(Keys key);
    }
}