using System.Windows.Forms;

namespace WoWFarmBot
{
    /// <summary>
    /// 默认的按键输入服务，内部调用 WinAPI 按键发送
    /// </summary>
    public class DefaultInputService : IInputService
    {
        private readonly Form1 _form;

        // 通过构造函数传入 Form1，以便调用原有的 BackPressKey
        public DefaultInputService(Form1 form)
        {
            _form = form;
        }

        public void PressKey(Keys key)
        {
            // 这里调用你原有的按键发送逻辑
            // 比如：_form.BackPressKey(key);
            // 假设 Form1 有一个公有方法：PressKey(Keys key)
            _form.BackPressKey(key);
        }
    }
}