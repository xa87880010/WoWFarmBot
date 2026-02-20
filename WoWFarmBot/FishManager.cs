using CSCore.CoreAudioAPI;
using System;
using System.ComponentModel;
using System.Drawing;
using System.Media;
using System.Runtime.InteropServices;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace WoWFarmBot
{
    /// <summary>
    /// 钓鱼管理器：负责实现自动钓鱼逻辑，包括抛竿、音量检测、浮漂识别、自动补饵等
    /// </summary>
    public class FishingManager
    {
        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("gdi32.dll")]
        private static extern uint GetPixel(IntPtr hdc, int x, int y);
        // 🎣 钓鱼相关配置常量
        private const float _highSoundThreshold = 0.16F; // 声音检测阈值
        private static readonly System.Drawing.Point BasePoint = new System.Drawing.Point(1113, 195); // 基准点（浮漂位置）

        // 🧠 钓鱼状态变量
        private bool _isRunning = false;
        private bool _findYupiao = false; // 是否已抛竿，等待浮漂
        private DateTime _baitTime = DateTime.MinValue; // 上次补饵时间
        private DateTime _fishingStopTime; // 计划停止时间
        private float _maxSoundDetected = 0F;
        private TimeSpan _fishingDuration = TimeSpan.Zero;

        // 🔐 线程安全与控制
        private CancellationTokenSource _cancellationTokenSource;// 倒计时相关字段（单位：秒）
        private Task _fishingTask;

        // 📡 事件：用于通知 UI 或外部逻辑
        public event Action<string>? OnLog;           // 日志输出
        public event Action<bool>? OnFishingStateChanged; // 钓鱼状态改变：true=运行中
        public event Action<float>? OnMaxSoundUpdated;    // 最大音量更新
        public event Action<int, int>? OnCountdownUpdated;  // 分钟, 秒
        public event Action? OnCountdownFinished;          // 倒计时结束事件


        private bool _hasBaitedInitially = false; // 是否已在启动时上过第一次饵

                                                  
        private int _totalCountdownSeconds = 0;     // 总倒计时秒数
        private int _remainingSeconds = 0;         // 剩余秒数
        private CancellationTokenSource _countdownTokenSource;  // 用于停止倒计时
        private Task _countdownTask;               // 倒计时任务

        /// <summary>
        /// 开始钓鱼模式，持续指定的分钟数
        /// </summary>
        /// <param name="durationMinutes">钓鱼时长（分钟）</param>
        /// 
        private readonly IInputService _inputService;
        // 1. 定义按键配置

        
        private readonly KeyBindings _keyBindings;

        public FishingManager(IInputService inputService, KeyBindings keyBindings)
        {
            _inputService = inputService;
            _keyBindings = keyBindings;
        }

        private void CastFishingRod()
        {
            _inputService.PressKey(_keyBindings.FishCastKey);
        }

        private void ReelInFish()
        {
            _inputService.PressKey(_keyBindings.FishReelKey);
        }

        private void CheckAndAutoBait()
        {
            if (!_hasBaitedInitially)
            {
                OnLog?.Invoke("🎣 首次运行，执行初始上饵动作");
                _inputService.PressKey(_keyBindings.FishBaitKey); // 按配置的上饵键
                _hasBaitedInitially = true; // 标记已首次上饵
                _baitTime = DateTime.Now; // 同时将当前时间作为“上次上饵时间”
                Thread.Sleep(1500);
                return; // 首次上饵后直接返回，避免重复在这一帧触发多次
            }
            // 每 10 分钟自动补饵一次
            if (_baitTime == DateTime.MinValue || (DateTime.Now - _baitTime).TotalSeconds >= 600)
            {
                try
                {
                  
                    OnLog?.Invoke("⏰ 自动补饵：按上饵键（NUM9）");
                    _inputService.PressKey(_keyBindings.FishBaitKey); // 执行上饵按键
                    _baitTime = DateTime.Now; // 重置为当前时间
                    Thread.Sleep(1500);
                }
                catch (Exception ex)
                {
                    OnLog?.Invoke($"❌ 补饵操作异常: {ex.Message}");
                }
            }
        }

        private async Task RunCountdownAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested && _remainingSeconds > 0)
                {
                    int minutes = _remainingSeconds / 60;
                    int seconds = _remainingSeconds % 60;

                    // 🆕 触发倒计时更新事件，通知 UI 刷新显示
                    OnCountdownUpdated?.Invoke(minutes, seconds);

                    // 等待 1 秒
                    await Task.Delay(1000, ct);

                    // 倒计时减 1 秒
                    _remainingSeconds--;
                }

                // 倒计时结束
                if (_remainingSeconds <= 0)
                {
                    OnCountdownFinished?.Invoke(); // 通知 UI：倒计时结束，应该停止钓鱼
                }
            }
            catch (OperationCanceledException)
            {
                // 正常退出
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"❌ 倒计时任务异常: {ex.Message}");
            }
        }
        public void Start(float durationMinutes)
        {
            if (_isRunning) return;

            _isRunning = true;
            _fishingDuration = TimeSpan.FromMinutes(durationMinutes);
            _fishingStopTime = DateTime.Now + _fishingDuration;

            // 🆕 倒计时相关初始化
            _totalCountdownSeconds = (int)(durationMinutes * 60);  // 总秒数
            _remainingSeconds = _totalCountdownSeconds;

            _baitTime = DateTime.Now;
            _cancellationTokenSource = new CancellationTokenSource();

            // 🆕 启动倒计时任务
            _countdownTokenSource = new CancellationTokenSource();
            _countdownTask = Task.Run(() => RunCountdownAsync(_countdownTokenSource.Token), _countdownTokenSource.Token);

            // 🆕 启动钓鱼主循环
            _fishingTask = Task.Run(() => FishingLoopAsync(_cancellationTokenSource.Token), _cancellationTokenSource.Token);

            OnFishingStateChanged?.Invoke(true);
            OnLog?.Invoke($"🎣 开始钓鱼，预计持续时间：{durationMinutes} 分钟");
            OnLog?.Invoke($"⏳ 倒计时已启动：{_totalCountdownSeconds / 60}分{_totalCountdownSeconds % 60}秒");
        }

        /// <summary>
        /// 停止钓鱼
        /// </summary>
        public void Stop()
        {
            if (!_isRunning) return;

            _isRunning = false;

            // 取消主钓鱼任务
            _cancellationTokenSource?.Cancel();

            // 取消倒计时任务
            _countdownTokenSource?.Cancel();

            // 等待任务结束（可选）
            try
            {
                _fishingTask?.Wait(1000);
                _countdownTask?.Wait(1000);
            }
            catch { /* 忽略等待异常 */ }

            OnFishingStateChanged?.Invoke(false);
            OnLog?.Invoke("⏹️ 钓鱼已停止");
        }

        /// <summary>
        /// 钓鱼主循环（异步任务）
        /// </summary>
        private async Task FishingLoopAsync(CancellationToken ct)
        {
            try
            {
                while (!ct.IsCancellationRequested)
                {
                    // 1. 自动补饵逻辑（每 10 分钟一次）
                    CheckAndAutoBait();

                    // 2. 检测是否已抛竿
                    if (!_findYupiao)
                    {
                        CastFishingRod();                       
                        OnLog?.Invoke("🎣 已抛竿，等待浮漂出现...");
                        await Task.Delay(1000, ct);
                    }                 
                     // 3. 检测浮漂 & 音量（是否鱼上钩）
                        CheckFloatAndBite(ct);
                   // 间隔 1 秒
                    await Task.Delay(200, ct);
                }
            }
            catch (OperationCanceledException)
            {
                // 正常退出
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"❌ 钓鱼循环异常: {ex.Message}");
            }
            finally
            {
                _isRunning = false;
                OnFishingStateChanged?.Invoke(false);
                OnLog?.Invoke("🛑 钓鱼任务已结束");
            }
        }

        /// <summary>
        /// 模拟按下按键抛竿（D1键）
        /// </summary>
       

        /// <summary>
        /// 检测浮漂位置和声音，判断是否鱼上钩
        /// </summary>
        private void CheckFloatAndBite(CancellationToken ct)
        {
            // 模拟：检测浮漂颜色（这里只是示意，实际应调用 GetPixel 或图像识别）
            bool yupiaoFound = SimulateYupiaoDetection();

            if (!yupiaoFound)
            {
                OnLog?.Invoke("❌ 未找到浮漂，重新抛竿");
                _findYupiao = false;
                
            }
            else
            {
                float currentSound = GetGameSoundLevel;
                if (currentSound > _highSoundThreshold)
                {
                  //  Logger.AddLog("currentSound:" + currentSound.ToString());
                    OnLog?.Invoke($"🐟 检测到鱼上钩！音量: {currentSound:F4}");
                    _maxSoundDetected = Math.Max(_maxSoundDetected, currentSound);
                    OnMaxSoundUpdated?.Invoke(_maxSoundDetected);

                    // 延迟后抬杆
                    ReelInFish();
                    _findYupiao = false; // 重置，等待下次抛竿

                    // 可加入随机延迟模拟真实操作
                    Thread.Sleep(new Random().Next(300, 800));
                    Thread.Sleep(2000);                 
                }
            }             
          
          
        }

        /// <summary>
        /// 检测浮漂是否存在（返回 true 表示找到浮漂）
        /// 通过检测屏幕指定坐标的颜色来判断浮漂状态
        /// </summary>
        private readonly System.Drawing.Point basePoint = new System.Drawing.Point(1113, 195); // 基准监测点
        private bool SimulateYupiaoDetection()
        {
            IntPtr dc = IntPtr.Zero;
            try
            {
                // 获取屏幕设备上下文（IntPtr.Zero 表示整个屏幕）
                dc = GetDC(IntPtr.Zero);

                // 获取基准点的颜色
                uint c1 = GetPixel(dc, basePoint.X, basePoint.Y);

                // 颜色值 65300 对应特定的浮漂状态（需根据实际游戏环境校准）
                if (c1 == 65300)
                {
                    _findYupiao = true;
                    OnLog?.Invoke($"找到浮漂，有效互动范围：等待浮漂跳动，颜色值：{c1}");
                    return true;
                }
                else
                {
                    _findYupiao = false;
                    OnLog?.Invoke($"无效范围：重新抛竿, 颜色值：{c1}");
                    return false;
                }
            }
            catch (Exception ex)
            {
                OnLog?.Invoke($"浮漂检测异常: {ex.Message}");
                return false;
            }
            finally
            {
                // 释放设备上下文
                if (dc != IntPtr.Zero)
                {
                    ReleaseDC(IntPtr.Zero, dc);
                }
            }
        }

        /// <summary>
        /// 模拟检测当前游戏音量（返回 0.0 ~ 1.0）
        /// 实际应调用 GetGameSoundLevel
        /// </summary>

        /// <summary>
        /// 获取游戏音量级别
        /// </summary>
        /// 
        private float maxsound = 0;
        private float GetGameSoundLevel
        {
            get
            {
                using (var sessionManager = GetDefaultAudioSessionManager2(DataFlow.Render))
                {
                    using (var sessionEnumerator = sessionManager.GetSessionEnumerator())
                    {
                        foreach (var session in sessionEnumerator)
                        {
                            using (var audioSessionControl2 = session.QueryInterface<AudioSessionControl2>())
                            {
                                var process = audioSessionControl2.Process;
                                using (var audioMeterInformation = session.QueryInterface<AudioMeterInformation>())
                                {
                                    var value = audioMeterInformation.GetPeakValue();
                                    if (value != 0 && process != null)
                                    {
                                        string processName = process.ProcessName;
                                        if (processName == "WowClassic" || processName == "魔兽世界")
                                        {
                                            if (value > _maxSoundDetected)
                                            {
                                                _maxSoundDetected = value;
                                               // Logger.AddLog("maxsound:" + maxsound);
                                            }
                                            return value;
                                        }
                                    }
                                }
                            }
                        }
                    }
                }
                return -1;
            }
        }

        /// <summary>
        /// 获取默认音频会话管理器
        /// </summary>
        private static AudioSessionManager2 GetDefaultAudioSessionManager2(DataFlow dataFlow)
        {
            using (var enumerator = new MMDeviceEnumerator())
            {
                using (var device = enumerator.GetDefaultAudioEndpoint(dataFlow, Role.Multimedia))
                {
                    var sessionManager = AudioSessionManager2.FromMMDevice(device);
                    return sessionManager;
                }
            }
        }
        /// <summary>
        /// 检查是否需要自动补饵（每 10 分钟一次）
        /// </summary>

        /// <summary>
        /// 获取当前是否正在钓鱼
        /// </summary>
        public bool IsFishing => _isRunning;
    }
}

/*
  #region 钓鱼核心逻辑系统

        /// <summary>
        /// 钓鱼核心检测逻辑
        /// </summary>
        private bool FishDetectionLogic()
        {
            try
            {
                int remainingSeconds = (int)_fishingTimeLeft.TotalSeconds;
                int baitInterval = remainingSeconds % 600; // 每10分钟补一次饵

                // 自动补饵逻辑
                if (baitInterval < 3 && remainingSeconds > 600)
                {
                    if ((DateTime.Now - _baitTime).TotalSeconds > 600)
                    {
                        Logger.AddLog("600秒自动补饵");
                        BackPressKey(Keys.D9);
                        Thread.Sleep(3000);
                        _baitTime = DateTime.Now;
                    }
                }

                // 抛竿逻辑
                if (!findyupiao)
                {
                    Logger.AddLog("开始抛竿");
                    BackPressKey(Keys.D1);
                    Thread.Sleep(GCD);
                    findyupiao = true;
                }
                else
                {
                    // 浮漂位置监测
                    IntPtr dc = GetDC(IntPtr.Zero);
                    System.Drawing.Point p = new System.Drawing.Point(MousePosition.X, MousePosition.Y);
                    int c = GetPixel(dc, p);
                    int c1 = GetPixel(dc, basePoint);

                    if (c1 == 65300)
                    {
                        Logger.AddLog("找到浮漂，有效互动范围：等待浮漂跳动");
                    }
                    else
                    {
                        Logger.AddLog("无效范围：重新抛竿,Color：" + c1.ToString());
                        findyupiao = false;
                        return false;
                    }

                    // 音量检测逻辑（鱼上钩判定）
                    float currentSound = GetGameSoundLevel;
                    if (currentSound > _highSoundThreshold)
                    {
                        Random rand = new Random();
                        Logger.AddLog($"检测到鱼上钩! 音量: {currentSound:F4}");
                        Thread.Sleep(rand.Next(300, 800));
                        BackPressKey(Keys.NumPad9);
                        Logger.AddLog("抬杆收鱼！");
                        Thread.Sleep(2000);
                        findyupiao = false;
                        return true;
                    }
                }
                return false;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"钓鱼逻辑异常: {ex.Message}");
                return false;
            }
        }

       

        /// <summary>
        /// 钓鱼定时器事件处理
        /// </summary>
        private void FishingTimer_Tick(object sender, EventArgs e)
        {
            if (_isRunning)
            {
                _fishingTimeLeft = _fishingStopTime - DateTime.Now;
                label1_Form2.Text = $"{(int)_fishingTimeLeft.TotalMinutes:D2}:{_fishingTimeLeft.Seconds:D2}";

                // 时间到自动关机逻辑
                if (_fishingTimeLeft.TotalSeconds <= 0)
                {
                    if (checkBox1_Form2.Checked)
                    {
                        Logger.AddLog("钓鱼时间到，准备关机...");
                        System.Diagnostics.Process.Start("shutdown", "/s /t 0");
                    }
                    StopFishing();
                    return;
                }

                // 执行钓鱼逻辑
                FishDetectionLogic();
            }
        }

        /// <summary>
        /// 后台工作线程执行函数
        /// </summary>
        void m_Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            while (_isRunning)
            {
                StartFishing(); // 初始化
                FishDetectionLogic();
                Thread.Sleep(1000);
            }
        }

        /// <summary>
        /// 开始钓鱼初始化
        /// </summary>
        private void StartFishing()
        {
            if (!_isRunning) return;

            _fishingStopTime = DateTime.Now + TimeSpan.FromMinutes((int)numericUpDown1.Value);
            _isWaitingForFish = false;
            _maxSoundDetected = 0;
            _baitTime = DateTime.Now;

            if (_fishingTimer == null)
            {
                _fishingTimer = new System.Windows.Forms.Timer();
                _fishingTimer.Interval = 1000;
                _fishingTimer.Tick += FishingTimer_Tick;
            }
            _fishingTimer.Start();

            Logger.AddLog($"开始钓鱼模式，时长: {numericUpDown1.Value} 分钟");
            UpdateFishingUI(true);
        }

        #endregion
 */