using CSCore;
using CSCore.CoreAudioAPI;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Emit;
using OpenCvSharp;
using OpenCvSharp.Extensions;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.IO;
using System.Linq;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Threading;
using System.Windows.Forms;
using Tesseract;

// 解决 MethodInvoker 命名冲突
using WinFormsMethodInvoker = System.Windows.Forms.MethodInvoker;



namespace WoWFarmBot
{
    public partial class Form1 : Form
    {
        #region Windows API 导入和常量定义

        // Windows 消息常量
        const int WM_KEYDOWN = 0x0100;  // 按键按下消息
        const int WM_KEYUP = 0x0101;    // 按键抬起消息
        const int WM_HOTKEY = 0x0312;   // 热键消息

        // 热键ID常量
        private const int HOTKEY_ID_START = 1;  // 启动热键
        private const int HOTKEY_ID_STOP = 2;   // 停止热键
        private const int HOTKEY_ID_EXIT = 3;   // 退出热键

        // Windows API 导入
        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern IntPtr FindWindow(string lpClassName, string lpWindowName);

        [DllImport("user32.dll")]
        private static extern bool RegisterHotKey(IntPtr hWnd, int id, uint fsModifiers, uint vk);

        [DllImport("user32.dll")]
        private static extern bool UnregisterHotKey(IntPtr hWnd, int id);

        [DllImport("gdi32.dll")]
        private static extern int GetPixel(IntPtr hdc, System.Drawing.Point p);

        [DllImport("user32.dll")]
        private static extern IntPtr GetDC(IntPtr hwnd);

        [DllImport("user32.dll")]
        private static extern int ReleaseDC(IntPtr hwnd, IntPtr hdc);

        [DllImport("user32.dll", CharSet = CharSet.Auto)]
        private static extern int SendMessage(IntPtr hWnd, int Msg, Keys keyCode, int lParam);

        [DllImport("user32.dll")]
        [return: MarshalAs(UnmanagedType.Bool)]
        private static extern bool GetWindowRect(IntPtr hwnd, out RECT rectangle);

        [StructLayout(LayoutKind.Sequential)]
        private struct RECT
        {
            public int Left;
            public int Top;
            public int Right;
            public int Bottom;
        }

        #endregion

        #region 游戏配置和状态变量

        // 游戏基本配置
        internal int GCD = 1500;                    // 技能公共冷却时间(毫秒)
        private string _windowTitle = "魔兽世界";     // 游戏窗口标题
        public static IntPtr hWnd = IntPtr.Zero;    // 游戏窗口句柄

        // 游戏界面坐标配置
        internal Rectangle healthRect = new Rectangle(222, 80, 52, 17);      // 生命值区域
        internal Rectangle manaRect = new Rectangle(222, 97, 52, 17);        // 法力值区域
        internal Rectangle targethelthRect = new Rectangle(507, 80, 52, 17); // 目标生命值区域
        internal Rectangle distanceRect1 = new Rectangle(1216, 869, 50, 44); // 距离插件区域1
        internal Rectangle distanceRect2 = new Rectangle(1287, 869, 55, 44); // 距离插件区域2
        internal Rectangle targetdebuffRect = new Rectangle(429, 119, 210, 80); // 目标Debuff区域
        internal Rectangle chajianlocationRect = Rectangle.FromLTRB(755, 132, 900, 189); // 插件位置区域
        internal Rectangle xlocationRect = Rectangle.FromLTRB(759, 135, 805, 181); // X坐标区域
        internal Rectangle ylocationRect = Rectangle.FromLTRB(815, 135, 862, 181); // Y坐标区域
        internal Rectangle directionRect = Rectangle.FromLTRB(2382, 131, 2441, 183); // 朝向区域
        internal Rectangle mebuffRect = Rectangle.FromLTRB(1596, 7, 2244, 175); // Buff区域

        // HSV颜色范围定义
        internal Scalar healthLower = new Scalar(35, 100, 100);   // 生命值绿色下限
        internal Scalar healthUpper = new Scalar(90, 255, 255);   // 生命值绿色上限
        internal Scalar manaLower = new Scalar(100, 100, 100);    // 法力值蓝色下限
        internal Scalar manaUpper = new Scalar(130, 255, 255);    // 法力值蓝色上限

        // 战斗相关配置
       
        internal Random _r = new Random();             // 随机数生成器

        #endregion

        #region 战斗系统状态变量

        // 战斗状态跟踪
        internal bool _InFight = false;          // 是否在战斗中
        internal bool _IsCasting = false;        // 是否正在施法
        internal bool _targetAttackAble = false; // 目标是否可攻击
        internal bool _targetDead = false;       // 目标是否死亡
        internal bool _isLaunched;               // 战斗类运行状态标志
        internal float _Mehelth = 0;             // 自身生命值
        internal float _MeMana = 0;              // 自身法力值
        internal float _Targethelth = 0;         // 目标生命值
        internal float _Targetdistance = 100f;   // 目标距离
        internal float _Targetdistance1 = 100f;  // 目标距离1
        internal float _Targetdistance2 = 100f;  // 目标距离2
        internal float _meDirection = 0;         // 自身朝向
        internal ulong _lastTarget;              // 上一个目标GUID
        internal ulong _currentTarget;           // 当前目标GUID
        internal uint _target;                   // 目标地址
        internal uint _oldTarget;                // 旧目标地址

        // Debuff管理
        internal string[] _targetdebuffname = new string[0]; // 目标Debuff名称
        internal string[] _targetdebuff = new string[0];     // 目标Debuff详情

        // 战斗控制变量
        internal bool _isRunning = false;        // 程序运行状态
        internal Thread _mainThread;             // 主逻辑线程
        internal Thread _combatThread;           // 战斗线程
        internal string _currentFightClassFile = string.Empty;  // 当前加载的战斗类文件名
        internal Point2f _location = new Point2f(0f, 0f); // 当前坐标
        internal LinkedList<Point2f> _xunhuanpoint = new LinkedList<Point2f>(); // 循环路径点
        internal LinkedListNode<Point2f> _currentPathNode; // 当前路径节点

        // 线程同步
        internal readonly object _stateLock = new object(); // 状态同步锁

        #endregion

        #region 钓鱼系统状态变量

        // 钓鱼配置参数


        // 钓鱼控制变量


        private FishingManager _fishingManager ;
        private float    _maxsound = 0;
        //private OLAService _olaService;

        // 钓鱼后台线程


        #endregion

        #region 构造函数和初始化

        /// <summary>
        /// 窗体构造函数 - 初始化所有组件和系统
        /// </summary>
        public Form1()
        {
            InitializeComponent();
            Logger.Initialize(richTextBoxLog);
            LoadFish();     
             // 窗体基础设置
            this.StartPosition = FormStartPosition.CenterScreen;
            this.MinimumSize = new System.Drawing.Size(800, 600);
            this.DoubleBuffered = true;
           
            // 初始化后台工作线程  

            // UI和资源配置初始化            SetupUI();
            GetNameFightClassFiles();
            RestoreWindowPosition();

            // 游戏窗口初始化
            hWnd = FindWindow((string?)null, _windowTitle);
            if (hWnd != IntPtr.Zero)
            {
                GetWindowRect(hWnd, out RECT rect);
                Logger.AddLog("当前窗口ID：" + hWnd.ToString());
            }
            else
            {
                Logger.AddLog("没找到窗口ID");
            }

            // 路径点初始化
            InitializePathPoints();

            // 定时器和热键设置
            timer1.Interval = 500;
            RegisterGlobalHotKeys();
        }

        /// <summary>
        /// 初始化循环路径点
        /// </summary>
        /// 

        private void LoadFish()
        {
            // 2. 创建输入服务（依赖 Form1）
            IInputService inputService = new DefaultInputService(this); // 假设 FishingManager 在 Form1 中创建
            // 3. 创建 FishingManager 并注入依赖
            var keyBindings = new KeyBindings();
            _fishingManager = new FishingManager(inputService, keyBindings);
            _fishingManager.OnLog += msg => Logger.AddLog(msg);
            _fishingManager.OnFishingStateChanged += isRunning =>
            {
                this.Invoke((WinFormsMethodInvoker)delegate
                {
                    btnStart.Enabled = !isRunning;
                    btnPause.Enabled = isRunning;
                    labelStatus.Text = isRunning ? "钓鱼运行中..." : "钓鱼已停止";
                    labelStatus.ForeColor = isRunning ? Color.Green : Color.Red;
                });
            };
            _fishingManager.OnMaxSoundUpdated += max =>
            {
                _maxsound = max;
                this.Invoke((WinFormsMethodInvoker)delegate
                {
                    label6_Form2.Text = $"最大音量: {max:F4}";
                });
            };

            _fishingManager.OnCountdownUpdated += (minutes, seconds) =>
            {
                // 必须使用 Invoke，因为这是跨线程更新 UI！
                this.Invoke((WinFormsMethodInvoker)delegate
                {
                    label1_Form2.Text = $"{minutes:D2}:{seconds:D2}"; // 格式如 30:00, 00:05
                });
            };

            // 🆕 订阅倒计时结束事件 → 停止钓鱼并可选关闭程序
            _fishingManager.OnCountdownFinished += () =>
            {
                this.Invoke((WinFormsMethodInvoker)delegate
                {
                    Logger.AddLog("⏰ 倒计时结束，自动停止钓鱼！");              
                    btnPause_Click(null, null); // 调用停止按钮逻辑，也可以扩展为自动关闭程序
                });
            };                       
        }

        private void InitializePathPoints()
        {
            _xunhuanpoint.AddLast(new Point2f(58.4f, 68.8f));
            _xunhuanpoint.AddLast(new Point2f(60f, 64.8f));
            _xunhuanpoint.AddLast(new Point2f(61.6f, 62.2f));
            _xunhuanpoint.AddLast(new Point2f(60f, 64.8f));
            _currentPathNode = _xunhuanpoint.First;
        }

        /// <summary>
        /// 窗体关闭事件处理
        /// </summary>
        protected override void OnFormClosing(FormClosingEventArgs e)
        {
            SaveWindowPosition();
            UnregisterGlobalHotKeys();
            base.OnFormClosing(e);
        }

        #endregion

        #region UI设置和窗口管理

        /// <summary>
        /// 设置UI初始状态
        /// </summary>
        private void SetupUI()
        {
            this.Text = "WoW自动化辅助工具";
        }

        /// <summary>
        /// 保存窗口位置配置
        /// </summary>
        private void SaveWindowPosition()
        {
            Properties.Settings.Default.WindowLocation = this.Location;
            Properties.Settings.Default.WindowState = this.WindowState == FormWindowState.Maximized;
            Properties.Settings.Default.Save();
        }

        /// <summary>
        /// 恢复窗口位置配置
        /// </summary>
        private void RestoreWindowPosition()
        {
            if (Properties.Settings.Default.WindowLocation != null)
            {
                this.Location = Properties.Settings.Default.WindowLocation;
            }
            if (Properties.Settings.Default.WindowState)
            {
                this.WindowState = FormWindowState.Maximized;
            }
        }

        #endregion

        #region 热键管理系统

        /// <summary>
        /// 注册全局热键
        /// </summary>
        private void RegisterGlobalHotKeys()
        {
            // 注册小键盘+为启动热键
            RegisterHotKey(this.Handle, HOTKEY_ID_START, 0, 0x6B);
            // 注册小键盘-为停止热键
            RegisterHotKey(this.Handle, HOTKEY_ID_STOP, 0, 0x6D);
            // 注册 Alt+C 为退出程序热键
            RegisterHotKey(this.Handle, HOTKEY_ID_EXIT, 0x0001, 0x43);

            Logger.AddLog("全局热键已注册: 小键盘+启动, 小键盘-停止, Alt+C退出");
        }

        /// <summary>
        /// 注销全局热键
        /// </summary>
        private void UnregisterGlobalHotKeys()
        {
            UnregisterHotKey(this.Handle, HOTKEY_ID_START);
            UnregisterHotKey(this.Handle, HOTKEY_ID_STOP);
            UnregisterHotKey(this.Handle, HOTKEY_ID_EXIT);
        }

        /// <summary>
        /// 处理Windows消息和热键事件
        /// </summary>
        protected override void WndProc(ref Message m)
        {
            base.WndProc(ref m);

            if (m.Msg == WM_HOTKEY)
            {
                int id = m.WParam.ToInt32();

                switch (id)
                {
                    case HOTKEY_ID_START:
                        if (!_isRunning)
                        {
                            this.BeginInvoke(new Action(() => btnStart_Click(null, null)));
                        }
                        break;
                    case HOTKEY_ID_STOP:
                        if (_isRunning)
                        {
                            this.BeginInvoke(new Action(() => btnPause_Click(null, null)));
                        }
                        break;
                    case HOTKEY_ID_EXIT:
                        this.BeginInvoke(new Action(() =>
                        {
                            Logger.AddLog("收到退出热键 Alt+C，正在退出程序...");
                            btnStop_Click(null, null);
                        }));
                        break;
                }
            }
        }

        #endregion

        #region 战斗类文件管理系统

        /// <summary>
        /// 获取战斗类文件列表
        /// </summary>
        private void GetNameFightClassFiles()
        {
            try
            {
                string currentDir = Environment.CurrentDirectory;
                string fightClassPath = Path.Combine(currentDir, "Resources", "fightclass");

                if (Directory.Exists(fightClassPath))
                {
                    string[] txtFiles = Directory.GetFiles(fightClassPath, "*.txt");
                    string[] csFiles = Directory.GetFiles(fightClassPath, "*.cs");
                    var allFiles = txtFiles.Concat(csFiles).ToArray();

                    foreach (string file in allFiles)
                    {
                        string fileName = Path.GetFileName(file);
                        comboBoxFightClass.Items.Add(fileName);
                    }

                    if (comboBoxFightClass.Items.Count > 0)
                    {
                        string lastFightClass = Properties.Settings.Default.LastFightClass;
                        if (!string.IsNullOrEmpty(lastFightClass) && comboBoxFightClass.Items.Contains(lastFightClass))
                        {
                            comboBoxFightClass.SelectedIndex = comboBoxFightClass.Items.IndexOf(lastFightClass);
                            Logger.AddLog($"已加载 {comboBoxFightClass.Items.Count} 个战斗类配置，恢复上次选择: {lastFightClass}");
                        }
                        else
                        {
                            comboBoxFightClass.SelectedIndex = 0;
                            Logger.AddLog($"已加载 {comboBoxFightClass.Items.Count} 个战斗类配置");
                        }
                    }
                    else
                    {
                        Logger.AddLog("未找到战斗类配置文件");
                    }
                }
                else
                {
                    Logger.AddLog("fightclass 文件夹不存在");
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"加载战斗类文件失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 战斗类下拉框选择变更事件
        /// </summary>
        private void comboBoxFightClass_SelectedIndexChanged(object sender, EventArgs e)
        {
            if (comboBoxFightClass.SelectedIndex >= 0)
            {
                string selectedFile = comboBoxFightClass.SelectedItem.ToString();
                Properties.Settings.Default.LastFightClass = selectedFile;
                Properties.Settings.Default.Save();
            }
        }

        #endregion

        #region 战斗类动态加载系统

        private object ssInstance; // 战斗类实例
        private Type ssType;       // 战斗类类型

        /// <summary>
        /// 动态加载战斗类文件
        /// </summary>
        private bool LoadFightClassFile(string fileName)
        {
            try
            {
                string currentDir = Environment.CurrentDirectory;
                string fightClassPath = Path.Combine(currentDir, "Resources", "fightclass", fileName);

                if (!File.Exists(fightClassPath))
                {
                    Logger.AddLog($"战斗类文件不存在: {fileName}");
                    return false;
                }

                string fileContent = File.ReadAllText(fightClassPath);
                Logger.AddLog($"正在加载文件: {fileName}");

                // 使用 Roslyn 编译
                var syntaxTree = CSharpSyntaxTree.ParseText(fileContent);

                // 添加所有必需的程序集引用
                var references = new List<MetadataReference>
                {
                    MetadataReference.CreateFromFile(typeof(object).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(Enum).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(List<>).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(MarshalByRefObject).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(System.Windows.Forms.Form).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(System.Drawing.Bitmap).Assembly.Location),
                    MetadataReference.CreateFromFile(typeof(Component).Assembly.Location),
                    MetadataReference.CreateFromFile(Assembly.GetExecutingAssembly().Location),
                };

                // 添加运行时程序集
                var runtimeDir = Path.GetDirectoryName(typeof(object).Assembly.Location);
                references.Add(MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Runtime.dll")));
                references.Add(MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.Collections.dll")));
                references.Add(MetadataReference.CreateFromFile(Path.Combine(runtimeDir, "System.ComponentModel.Primitives.dll")));

                var compilation = CSharpCompilation.Create(
                    assemblyName: Guid.NewGuid().ToString(),
                    syntaxTrees: new[] { syntaxTree },
                    references: references,
                    options: new CSharpCompilationOptions(OutputKind.DynamicallyLinkedLibrary));

                using var ms = new MemoryStream();
                EmitResult result = compilation.Emit(ms);

                if (!result.Success)
                {
                    foreach (var diagnostic in result.Diagnostics)
                        Logger.AddLog($"编译错误: {diagnostic.GetMessage()}");
                    return false;
                }

                ms.Seek(0, SeekOrigin.Begin);
                var assembly = Assembly.Load(ms.ToArray());

                // 自动查找实现了 ICombatModule 接口的类
                Type combatModuleType = null;
                foreach (Type type in assembly.GetTypes())
                {
                    if (typeof(ICombatModule).IsAssignableFrom(type) && !type.IsInterface && !type.IsAbstract)
                    {
                        combatModuleType = type;
                        Logger.AddLog($"找到战斗类: {type.FullName}");
                        break;
                    }
                }

                if (combatModuleType == null)
                {
                    Logger.AddLog($"错误：未找到实现 ICombatModule 接口的类");
                    return false;
                }

                // 尝试创建实例，首先尝试带 Form1 参数的构造函数
                ICombatModule combatModule = null;
                try
                {
                    var constructor = combatModuleType.GetConstructor(new[] { typeof(Form1) });
                    if (constructor != null)
                    {
                        combatModule = (ICombatModule)constructor.Invoke(new object[] { this });
                        Logger.AddLog($"使用带 Form1 参数的构造函数创建实例");
                    }
                    else
                    {
                        combatModule = (ICombatModule)Activator.CreateInstance(combatModuleType);
                        Logger.AddLog($"使用无参构造函数创建实例");
                    }
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"创建实例失败: {ex.Message}");
                    return false;
                }

                this.ssInstance = combatModule;
                this.ssType = combatModuleType;
                Logger.AddLog($"战斗类加载成功: {fileName}");
                return true;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"加载战斗类文件失败: {ex.Message}");
                return false;
            }
        }

        #endregion

        public void PressKey(Keys key)
        {
            BackPressKey(key);
        }

        #region 主控制按钮事件处理

        /// <summary>
        /// 启动按钮点击事件 - 根据当前标签页决定执行模式
        /// </summary>
        private void btnStart_Click(object sender, EventArgs e)
        {
            
                if (tabControl1.SelectedTab == tabPage2) // 钓鱼标签页
                {
                    if (!_fishingManager.IsFishing)
                    {
                        float minutes = (float)numericUpDown1.Value;
                        _fishingManager.Start(minutes);
                    }
                }
                else // 战斗标签页
                {
                    if (!_isRunning)
                        StartCombatMode();
                }
            
        }

        /// <summary>
        /// 暂停按钮点击事件
        /// </summary>
        private void btnPause_Click(object sender, EventArgs e)
        {
            if (tabControl1.SelectedTab == tabPage2)
            {
                if (_fishingManager.IsFishing)
                {
                    _fishingManager.Stop();
                }
            }
            else
            {
                PauseCombatMode();
            }
        }

        /// <summary>
        /// 停止按钮点击事件
        /// </summary>
        private void btnStop_Click(object sender, EventArgs e)
        {
            Logger.AddLog("【停止按钮被点击】用户请求停止程序，正在安全退出...");

            _isRunning = false;
           
          

            Logger.AddLog("所有运行状态已停止，正在执行标准关闭流程...");

            this.Invoke((WinFormsMethodInvoker)delegate
            {
                this.Close();
            });
        }

        #endregion

        #region 战斗模式控制方法

        /// <summary>
        /// 启动战斗模式
        /// </summary>
        private void StartCombatMode()
        {
            // 加载选中的战斗类文件
            if (comboBoxFightClass.SelectedIndex >= 0 && comboBoxFightClass.SelectedItem != null)
            {
                string selectedFile = comboBoxFightClass.SelectedItem.ToString() ?? string.Empty;
                if (!LoadFightClassFile(selectedFile))
                {
                    Logger.AddLog("启动失败：无法加载战斗类文件");
                    return;
                }
            }
            else
            {
                Logger.AddLog("启动失败：未选择战斗类");
                return;
            }

            _isRunning = true;
            labelStatus.Text = "状态：运行中...";
            labelStatus.ForeColor = Color.Green;
            btnStop.Enabled = true;

            // 启动主逻辑线程
            _mainThread = new Thread(MainLoop);
            _mainThread.IsBackground = true;
            _mainThread.Start();

            // 启动战斗线程
            _combatThread = new Thread(CombatThreadLoop);
            _combatThread.IsBackground = true;
            _combatThread.Start();
        }

        /// <summary>
        /// 暂停战斗模式
        /// </summary>
        private void PauseCombatMode()
        {
            _isRunning = false;
            labelStatus.Text = "状态：已停止";
            labelStatus.ForeColor = Color.Red;
            timer1.Stop();

            // 等待线程结束
            if (_mainThread != null && _mainThread.IsAlive)
            {
                _mainThread.Join(1000);
            }
            if (_combatThread != null && _combatThread.IsAlive)
            {
                _combatThread.Join(1000);
            }

            Logger.AddLog("辅助程序已停止。");
        }

        #endregion


       

        #region 游戏控制和输入系统

        /// <summary>
        /// 后台发送按键消息
        /// </summary>
        public void BackPressKey(Keys keyCode)
        {
            if (hWnd != IntPtr.Zero)
            {
                Logger.AddLog("尝试按键进行：" + keyCode.ToString());
                SendMessage(hWnd, WM_KEYDOWN, keyCode, 0);
                int rs = _r.Next(-10, 100);
                Thread.Sleep(50 + rs);
                SendMessage(hWnd, WM_KEYUP, keyCode, 0);
            }
            else
            {
                Logger.AddLog("hWnd=0");
            }
        }

        /// <summary>
        /// 带延迟的按键发送
        /// </summary>
        public void BackPressKey(Keys keyCode, int delay)
        {
            if (hWnd != IntPtr.Zero)
            {
                Logger.AddLog($"尝试按键{delay}毫秒：" + keyCode.ToString());
                SendMessage(hWnd, WM_KEYDOWN, keyCode, 0);
                Thread.Sleep(50 + delay);
                SendMessage(hWnd, WM_KEYUP, keyCode, 0);
            }
            else
            {
                Logger.AddLog("hWnd=0");
            }
        }

        #endregion

        #region 主循环和状态更新系统

        /// <summary>
        /// 主循环逻辑
        /// </summary>
        private void MainLoop()
        {
            IntPtr gameHwnd = hWnd;

            if (gameHwnd == IntPtr.Zero)
            {
                Logger.AddLog("未找到魔兽世界窗口，请确保游戏已启动。");
                _isRunning = false;
                return;
            }

            Logger.AddLog("找到游戏窗口，开始主循环...");

            while (_isRunning)
            {
                try
                {
                    CaptureAndRecognize();
                    UpdateUI();
                    Thread.Sleep(100);
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"主循环异常: {ex.Message}");
                    Thread.Sleep(1000);
                }
            }
            Thread.Sleep(300);
        }

        /// <summary>
        /// 更新UI显示状态
        /// </summary>
        private void UpdateUI()
        {
            if (this.InvokeRequired)
            {
                this.Invoke(new Action(UpdateUI));
                return;
            }

            label1.Text = $"生命值：{GameState.MeHealth:F2}%";
            label2.Text = $"魔法值：{GameState.MeMana:F2}%";
            label3.Text = $"目标生命值：{GameState.TargetHealth:F2}%";
            label4.Text = $"目标距离：{_Targetdistance:F2}";

            if (GameState.TargetDebuffName.Length > 0)
            {
                label5.Text = "目标：debuff" + string.Join(", ", GameState.TargetDebuffName);
            }
            else
            {
                label5.Text = "无debuff";
            }

            label6.Text = $"战斗状态：{GameState.InFight.ToString():F2}";
            label7.Text = "当前坐标：" + _location.X + "," + _location.Y;
            label8.Text = "当前朝向：" + _meDirection;
        }

        #endregion

        #region 战斗AI和技能管理系统

        /// <summary>
        /// 战斗循环逻辑
        /// </summary>
        internal virtual void CombatRotation(int i)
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

                    if (GameState.TargetDead)
                    {
                        BackPressKey(Keys.D0);
                        Thread.Sleep(300);
                        return;
                    }

                    if (!GameState.TargetAttackAble)
                    {
                        Thread.Sleep(300);
                        return;
                    }

                    BackPressKey(Keys.NumPad9);
                    Thread.Sleep(300);

                    if (GameState.MeHealth <= 0.5 && GameState.MeMana >= 0.5)
                    {
                        BackPressKey(Keys.D3);
                        Thread.Sleep(GCD);
                    }

                    CastAndWaitColddown(Keys.D5, 10);
                    if (GameState.MeMana >= 0.5)
                    {
                        CastAndWaitColddown(Keys.D6, 10);
                    }
                }
                else
                {
                    if (GameState.MeHealth <= 0.6 && GameState.MeMana >= 0.6)
                    {
                        BackPressKey(Keys.D3);
                        Thread.Sleep(GCD);
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"CombatRotation失败: {ex.Message}\n{ex.StackTrace}");
            }
        }

        /// <summary>
        /// Buff管理逻辑
        /// </summary>
        internal virtual void CastBuff(int buffTimes)
        {
            try
            {
                if (GameState.InFight)
                {
                    if (GameState.MeBuff.Count == 0)
                    {
                        for (int i = 0; i < buffTimes; i++)
                        {
                            BackPressKey(Keys.Oemplus);
                            Thread.Sleep(GCD);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"Buff失败: {ex.Message}\n{ex.StackTrace}");
            }
        }

        #endregion

        #region 技能冷却管理系统

        // 使用字典存储每个技能的上次施放时间
        private Dictionary<Keys, DateTime> spellCooldowns = new Dictionary<Keys, DateTime>();
        private readonly object cooldownLock = new object();

        /// <summary>
        /// 施放技能并等待冷却
        /// </summary>
        private void CastAndWaitColddown(Keys spellkey, int iTime)
        {
            DateTime now = DateTime.Now;

            if (!spellCooldowns.ContainsKey(spellkey))
            {
                spellCooldowns[spellkey] = DateTime.MinValue;
            }

            TimeSpan cooldownElapsed = now - spellCooldowns[spellkey];
            TimeSpan cooldownTime = TimeSpan.FromSeconds(iTime);

            if (cooldownElapsed < cooldownTime)
            {
                // 技能冷却中
                return;
            }
            else
            {
                if (checkBox3.Checked)
                {
                    BackPressKey(new Random().Next(0, 2) == 0 ? Keys.W : Keys.S);
                }
                BackPressKey(spellkey);
                Thread.Sleep(GCD);
                spellCooldowns[spellkey] = now;
            }
        }

        #endregion

        #region 图像处理和OCR识别系统

        /// <summary>
        /// 截取屏幕截图
        /// </summary>
        private Bitmap CaptureScreen()
        {
            Bitmap screenshot = new Bitmap(Screen.PrimaryScreen.Bounds.Width,
                                         Screen.PrimaryScreen.Bounds.Height);
            using (Graphics g = Graphics.FromImage(screenshot))
            {
                g.CopyFromScreen(System.Drawing.Point.Empty, System.Drawing.Point.Empty, screenshot.Size);
            }
            return screenshot;
        }

        /// <summary>
        /// 从Bitmap中获取指定窗口坐标位置的颜色
        /// </summary>
        private int GetBitmapPixelColor(Bitmap screenshot, int offsetX, int offsetY, int x, int y)
        {
            try
            {
                int screenX = offsetX + x;
                int screenY = offsetY + y;

                if (screenX < 0 || screenY < 0 || screenX >= screenshot.Width || screenY >= screenshot.Height)
                {
                    return 0;
                }

                Color pixel = screenshot.GetPixel(screenX, screenY);
                return pixel.B << 16 | pixel.G << 8 | pixel.R;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"从Bitmap获取颜色失败: {ex.Message}");
                return 0;
            }
        }

        /// <summary>
        /// 裁剪图像指定区域
        /// </summary>
        private Bitmap CropImage(Bitmap source, Rectangle region)
        {
            if (region.Width > source.Width || region.Height > source.Height)
                throw new ArgumentException("裁剪区域大于原图");

            Bitmap cropped = new Bitmap(region.Width, region.Height);
            using (Graphics g = Graphics.FromImage(cropped))
            {
                g.DrawImage(source, new Rectangle(0, 0, cropped.Width, cropped.Height),
                                 region, GraphicsUnit.Pixel);
            }
            return cropped;
        }

        /// <summary>
        /// OCR文字识别
        /// </summary>
        private string RecognizeText(Bitmap image)
        {
            try
            {
                // 1. 处理路径：确保 tessdata 路径正确
                // 假设 tessdata 文件夹在 exe 的同级目录下
                string tessDataPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "tessdata");
                using (var engine = new TesseractEngine(tessDataPath, "eng", EngineMode.Default))
                {
                    // 添加多种横杠类型：减号-、破折号–、长横杠—、全角横杠－
                    engine.SetVariable("tessedit_char_whitelist", "1234567890%./"); // 只识别数字、横杠和特定字符 -–—－

                    Bitmap processedImage = PreprocessImage(image);
                    processedImage = CropBlackBorders(processedImage);
                    processedImage = AddMarginToTextEdges(processedImage);

                    // 将 Bitmap 保存为临时文件，然后用 Pix.LoadFromFile 加载
                    string tempPath = Path.GetTempFileName();
                    try
                    {
                        processedImage.Save(tempPath, System.Drawing.Imaging.ImageFormat.Png);
                        using (var pix = Pix.LoadFromFile(tempPath))
                        {
                            using (var page = engine.Process(pix, PageSegMode.SingleLine))
                            {
                                string text = page.GetText().Trim();
                                float confidence = page.GetMeanConfidence();

                                // 置信度过滤
                                if (confidence < 0.6f)
                                {
                                    return string.Empty;
                                }

                                return text;
                            }
                        }
                    }
                    finally
                    {
                        if (File.Exists(tempPath))
                        {
                            File.Delete(tempPath);
                        }
                    }
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"OCR识别失败: {ex.Message}");
                return string.Empty;
            }
        }

        /// <summary>
        /// 图像预处理
        /// </summary>
        private Bitmap PreprocessImage(Bitmap image)
        {
            using (Mat src = BitmapConverter.ToMat(image))
            using (Mat hsv = new Mat())
            using (Mat mask = new Mat())
            {
                try
                {
                    Cv2.CvtColor(src, hsv, ColorConversionCodes.BGR2HSV);
                    Scalar lowerWhite = new Scalar(0, 0, 200);
                    Scalar upperWhite = new Scalar(180, 30, 255);
                    Cv2.InRange(hsv, lowerWhite, upperWhite, mask);
                    return BitmapConverter.ToBitmap(mask);
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"图像预处理失败: {ex.Message}");
                    return new Bitmap(image);
                }
            }
        }

        /// <summary>
        /// 裁剪黑色边框
        /// </summary>
        private Bitmap CropBlackBorders(Bitmap image)
        {
            int top = 0, bottom = image.Height - 1;
            int left = 0, right = image.Width - 1;

            for (int y = 0; y < image.Height; y++)
            {
                if (!IsBlackRow(image, y))
                {
                    top = y;
                    break;
                }
            }

            for (int y = image.Height - 1; y >= 0; y--)
            {
                if (!IsBlackRow(image, y))
                {
                    bottom = y;
                    break;
                }
            }

            for (int x = 0; x < image.Width; x++)
            {
                if (!IsBlackColumn(image, x))
                {
                    left = x;
                    break;
                }
            }

            for (int x = image.Width - 1; x >= 0; x--)
            {
                if (!IsBlackColumn(image, x))
                {
                    right = x;
                    break;
                }
            }

            int width = right - left + 1;
            int height = bottom - top + 1;

            if (width <= 0 || height <= 0)
                return image;

            Rectangle cropArea = new Rectangle(left, top, width, height);
            return image.Clone(cropArea, image.PixelFormat);
        }

        /// <summary>
        /// 检查行是否为黑色
        /// </summary>
        private bool IsBlackRow(Bitmap image, int y, int threshold = 20)
        {
            for (int x = 0; x < image.Width; x++)
            {
                Color pixel = image.GetPixel(x, y);
                if (pixel.R > threshold || pixel.G > threshold || pixel.B > threshold)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 检查列是否为黑色
        /// </summary>
        private bool IsBlackColumn(Bitmap image, int x, int threshold = 20)
        {
            for (int y = 0; y < image.Height; y++)
            {
                Color pixel = image.GetPixel(x, y);
                if (pixel.R > threshold || pixel.G > threshold || pixel.B > threshold)
                    return false;
            }
            return true;
        }

        /// <summary>
        /// 为文字边缘添加留白
        /// </summary>
        private Bitmap AddMarginToTextEdges(Bitmap image)
        {
            int margin = 10;
            Bitmap paddedImage = new Bitmap(
                image.Width + margin * 2,
                image.Height + margin * 2
            );

            using (Graphics g = Graphics.FromImage(paddedImage))
            {
                g.Clear(Color.Black);
                g.DrawImage(image, margin, margin);
            }
            return paddedImage;
        }

        #endregion

        #region 状态识别和数据处理系统

        static RECT rect;
        private int offsetX = rect.Left;
        private int offsetY = rect.Top;

        /// <summary>
        /// 捕获并识别游戏状态
        /// </summary>
        #region 状态识别和数据处理系统



        /// <summary>
        /// 捕获并识别游戏状态
        /// </summary>
        private void CaptureAndRecognize()
        {
            try
            {
                // 获取窗口在屏幕上的位置（相对坐标偏移）
                using (Bitmap screenshot = CaptureScreen())
                {
                    try
                    {
                        // 从 Bitmap 获取魔兽世界窗口指定坐标的颜色
                        int castingColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1126, 1101);  // 施法状态颜色
                        int fightColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 2461, 1042); // 战斗状态颜色
                        int targetColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 447, 58);      // 目标状态颜色

                        // 颜色数组：210 - 红色，59302 - 黄色，53202 - 其他目标颜色
                        List<int> colorArray = new List<int> { 210, 53202, 6908009 }; // 包含敌对目标颜色

                        bool isTargetInArray = colorArray.Contains(targetColor);

                        // 死亡图标颜色检测
                        int deadColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 549, 83);

                        // 线程安全地更新共享状态
                        // 战斗状态备用检测点

                        lock (_stateLock)
                        {
                            // 施法状态判断
                            if (castingColor == 40704 || castingColor == 28833)
                            {
                                GameState.MeIsCasting = true;
                            }
                            else
                            {
                                GameState.MeIsCasting = false;
                            }

                            // 战斗状态判断（萨满的战斗判定，用的鱼肉宴席）
                            if (fightColor == 1524822|| fightColor == 2572561)
                            {
                                GameState.InFight = true;
                            }
                            else
                            {
                               // Logger.AddLog("fightColor:" + fightColor);
                                GameState.InFight = false;
                            }

                            // 死亡状态判断
                            if (deadColor == 53759)
                            {
                                GameState.TargetDead = true;
                                GameState.TargetAttackAble = false;
                                GameState.TargetHealth = 0;
                            }
                            else
                            {
                                GameState.TargetDead = false;
                            }

                            // 目标可攻击性判断
                            GameState.TargetAttackAble = (!GameState.TargetDead && isTargetInArray);

                            // 目标治疗可攻击性判断（友方目标为蓝色13762560）
                            if (targetColor == 13762560)
                            {
                                GameState.TargetHeaLAble = true;
                            }
                            else
                            {
                                GameState.TargetHeaLAble = false;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.AddLog($"识别基础状态失败: {ex.Message}\n{ex.StackTrace}");
                    }

                    try
                    {
                        // 2. 裁剪出生命值区域
                        using (Bitmap healthRegion = CropImage(screenshot, healthRect))
                        {
                            string healthText = RecognizeText(healthRegion);
                            float healthPercent = ParseHealthPercentage(healthText);
                            healthPercent = ValidatePercentage(healthPercent);
                            if (healthPercent >= 0f && healthPercent <= 1f)
                            {
                                lock (_stateLock)
                                {
                                    GameState.MeHealth = healthPercent;
                                }
                            }
                        }

                        // 3. 裁剪出魔法值区域
                        using (Bitmap manaRegion = CropImage(screenshot, manaRect))
                        {
                            string manaText = RecognizeText(manaRegion);
                            float manaPercent = ParseHealthPercentage(manaText);
                            manaPercent = ValidatePercentage(manaPercent);
                            if (manaPercent >= 0f && manaPercent <= 1f)
                            {
                                lock (_stateLock)
                                {
                                    GameState.MeMana = manaPercent;
                                }
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        Logger.AddLog($"OCR识别生命值失败: {ex.Message}\n{ex.StackTrace}");
                    }

                    // 4. 获取Buff状态
                    try
                    {
                        using (Bitmap buffRegion = CropImage(screenshot, mebuffRect))
                        {
                            lock (_stateLock)
                            {
                                // 匹配Buff图片
                                GameState.MeBuff = MatchBuffImage(buffRegion, "buff\\qs");
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        //Logger.AddLog($"Buff获取失败: {ex.Message}\n{ex.StackTrace}");
                    }

                    // 5. 痛苦ss
                    try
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
                                int jianColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1095, 1027); // 暗影箭
                                int xianColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1214, 1029);  // 献祭
                                int tongColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1371, 999);   // 痛苦诅咒
                                int fuColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1294, 1025);   // 腐蚀术
                                int fenColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1536, 1065);  // 生命分流
                                int shaoColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1133, 1022); // 烧尽
                                int lingColor = GetBitmapPixelColor(screenshot, offsetX, offsetY, 1164, 1024);   //灵魂之火

                                List<string> castOrder = new List<string>();

                                // 根据颜色判断Debuff状态并构建施法顺序
                                if (jianColor == 15265262) castOrder.Add("anyingjian");
                               // else { Logger.AddLog("jianColor:" + jianColor); }
                                if (xianColor == 16777215) castOrder.Add("xianji");
                               // else { Logger.AddLog("xianColor:" + xianColor); }
                                if (tongColor == 0) castOrder.Add("tongkuzuzhou");
                               /// else { Logger.AddLog("tongColor:" + tongColor); }
                                if (fuColor == 15658734) castOrder.Add("fushishu");
                           //     else { Logger.AddLog("fuColor:" + fuColor); }
                                if (fenColor == 789516|| fenColor == 855309)
                                {
                                    castOrder.Add("shengminfenliu");
                                 //   Logger.AddLog("找到fenColor:" + fenColor);
                                }
                               //  else { Logger.AddLog("fenColor:" + fenColor); }
                                if (shaoColor == 16777215) castOrder.Add("shaojin");
                              //  else { Logger.AddLog("shaoColor:" + shaoColor); }
                                if (lingColor == 16777215) castOrder.Add("linghunzhihuo");//990248
                                else { Logger.AddLog("lingColor:" + lingColor); }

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
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"状态识别失败: {ex.Message}\n堆栈：{ex.StackTrace}");
                Thread.Sleep(1000); // 暂停1秒后重试

                try
                {
                    // 自动重启逻辑
                    if (_isRunning)
                    {
                        btnStop_Click(null, null);
                    }
                    Thread.Sleep(1000);
                    if (!_isRunning)
                    {
                        btnStart_Click(null, null);
                    }
                }
                catch (Exception ex1)
                {
                    Logger.AddLog($"重启程序失败: {ex1.Message}\n堆栈：{ex1.StackTrace}");
                }
            }
        }

        #region 图像匹配和Buff识别系统

        /// <summary>
        /// 匹配Buff图片，返回匹配到的Buff名称列表
        /// </summary>
        private List<string> MatchBuffImage(Bitmap targetImage, string buffPath)
        {
            try
            {
                string currentDir = Environment.CurrentDirectory;
                string fullPath = Path.Combine(currentDir, "Resources", buffPath);

                if (!Directory.Exists(fullPath))
                {
                    Logger.AddLog($"Buff文件夹不存在: {fullPath}");
                    return new List<string>();
                }

                var matchedFiles = new List<string>();
                var imageFiles = Directory.GetFiles(fullPath, "*.png", SearchOption.AllDirectories);

                foreach (string imagePath in imageFiles)
                {
                    using (Bitmap template = new Bitmap(imagePath))
                    {
                        if (ContainsTemplate(targetImage, template))
                        {
                            string fileName = Path.GetFileNameWithoutExtension(imagePath);
                            matchedFiles.Add(fileName);
                        }
                    }
                }

                if (matchedFiles.Count == 0)
                {
                  //  Logger.AddLog($"未找到Buff图片");
                    return new List<string>();
                }
                else
                {
                    return matchedFiles;
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"匹配Buff图片失败: {ex.Message}");
                return new List<string>();
            }
        }

        /// <summary>
        /// 使用OpenCV模板匹配，判断大图是否包含小图
        /// </summary>
        private bool ContainsTemplate(Bitmap largeImage, Bitmap smallTemplate)
        {
            try
            {
                if (smallTemplate.Width > largeImage.Width || smallTemplate.Height > largeImage.Height)
                    return false;

                using (Mat largeMat = BitmapConverter.ToMat(largeImage))
                using (Mat templateMat = BitmapConverter.ToMat(smallTemplate))
                using (Mat result = new Mat())
                {
                    // 转换为灰度图像
                    Cv2.CvtColor(largeMat, largeMat, ColorConversionCodes.BGR2GRAY);
                    Cv2.CvtColor(templateMat, templateMat, ColorConversionCodes.BGR2GRAY);

                    // 模板匹配
                    Cv2.MatchTemplate(largeMat, templateMat, result, TemplateMatchModes.CCoeffNormed);

                    // 查找最佳匹配位置
                    Cv2.MinMaxLoc(result, out _, out double maxVal, out _, out _);

                    // 匹配阈值，大于0.8认为匹配成功
                    double matchThreshold = 0.8;
                    return maxVal >= matchThreshold;
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"模板匹配失败: {ex.Message}");
                return false;
            }
        }

        #endregion
        /// <summary>
        /// 验证并规范化生命值百分比
        /// </summary>
        private float ValidatePercentage(float tPercent)
        {
            if (tPercent < 0f || tPercent > 1f)
            {
                return -1f;
            }

            // 四舍五入到两位小数
            float normalized = (float)Math.Round(tPercent, 2);
            return normalized;
        }

        #endregion

        /// <summary>
        /// 解析生命值百分比
        /// </summary>
        private float ParseHealthPercentage(string text)
        {
            try
            {
                if (string.IsNullOrWhiteSpace(text))
                    return -1f;

                string cleanText = text.Trim()
                    .Replace(" ", "")
                    .Replace("\n", "")
                    .Replace("\r", "")
                    .Replace("O", "0")
                    .Replace("o", "0")
                    .Replace("l", "1")
                    .Replace("I", "1");

                var patterns = new[]
                {
                    new { Pattern = @"(\d+\.?\d*)%", IsPercent = true },
                    new { Pattern = @"(\d+)\s*/\s*(\d+)", IsPercent = false },
                    new { Pattern = @"(\d+\.?\d*)", IsPercent = true }
                };

                foreach (var pattern in patterns)
                {
                    var match = System.Text.RegularExpressions.Regex.Match(cleanText, pattern.Pattern);
                    if (match.Success)
                    {
                        if (pattern.IsPercent && float.TryParse(match.Groups[1].Value, out float percent))
                        {
                            float result = percent / 100f;
                            if (IsValidPercentage(result)) return result;
                        }
                        else if (!pattern.IsPercent && match.Groups.Count >= 3)
                        {
                            if (float.TryParse(match.Groups[1].Value, out float current) &&
                                float.TryParse(match.Groups[2].Value, out float max) &&
                                max > 0)
                            {
                                float result = current / max;
                                if (IsValidPercentage(result)) return result;
                            }
                        }
                    }
                }

                return -1f;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"解析异常: {ex.Message}");
                return -1f;
            }
        }

        /// <summary>
        /// 验证百分比有效性
        /// </summary>
        private bool IsValidPercentage(float value)
        {
            return value >= 0f && value <= 1f;
        }

        #endregion

        #region 移动和路径控制系统

        private static Random random = new Random();
        private float lastrightDirection = 0;
        private Point2f lastrightLocation = new Point2f(0, 0);

        /// <summary>
        /// 随机移动逻辑
        /// </summary>
        private void randomMove()
        {
            if (!checkBox1.Checked || GameState.InFight)
            {
                return;
            }
            else
            {
                if (GameState.TargetDead)
                {
                    BackPressKey(Keys.D0);
                    return;
                }
            }

            bool targetAttackAbleCopy;
            lock (_stateLock)
            {
                targetAttackAbleCopy = GameState.TargetAttackAble;
            }

            if (targetAttackAbleCopy)
            {
                BackPressKey(Keys.NumPad9);
                Thread.Sleep(GCD);
            }
            else
            {
                if (GameState.TargetAttackAble || GameState.InFight)
                {
                    return;
                }
                int rotateSeconds = random.Next(1, 500);
                BackPressKey(Keys.D, rotateSeconds);

                int moveSeconds = random.Next(3000, 7001);
                for (int i = 0; i * 1000 < moveSeconds; i++)
                {
                    BackPressKey(Keys.NumPad8);
                    if (GameState.TargetAttackAble || GameState.InFight)
                    {
                        return;
                    }
                    else
                    {
                        BackPressKey(Keys.W, 1000);
                    }
                }
            }
        }

        /// <summary>
        /// 计算两点间距离
        /// </summary>
        private double CalculateDistance(Point2f p1, Point2f p2)
        {
            double dx = p1.X - p2.X;
            double dy = p1.Y - p2.Y;
            return Math.Sqrt(dx * dx + dy * dy);
        }

        /// <summary>
        /// 计算目标方位角
        /// </summary>
        public static int CalculateHeading(float x1, float y1, float x2, float y2)
        {
            double dx = x2 - x1;
            double dy = y2 - y1;
            double radians = Math.Atan2(dx, -dy);
            double targetAngle = radians * (180.0 / Math.PI);

            if (targetAngle < 0)
            {
                targetAngle += 360.0;
            }

            return (int)Math.Round(targetAngle);
        }

        #endregion

        #region 战斗线程和宠物管理

        /// <summary>
        /// 战斗线程循环
        /// </summary>
        private void CombatThreadLoop()
        {
            Logger.AddLog("战斗线程已启动");

            while (_isRunning)
            {
                try
                {
                    if (checkBox1.Checked)
                    {
                        randomMove();
                    }
                    CombatRotation();
                    //CastBuff(3);
                    Thread.Sleep(100);
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"战斗线程异常: {ex.Message}");
                    Thread.Sleep(1000);
                }
            }
            Thread.Sleep(500);
            Logger.AddLog("战斗线程已停止");
        }
        internal virtual void CombatRotation()
        {
            try
            {
                if (ssInstance != null && ssType != null)
                {
                    ssType.GetMethod("CombatRotation").Invoke(ssInstance, null); // 调用 选中文件 的 CombatRotation()
                }
                else
                {
                    // 如果 ss.cs 未加载，执行默认逻辑（可选）
                    Logger.AddLog(" 战斗Clsss文件未加载，使用默认 CombatRotation()");
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"CombatRotation失败: {ex.Message}\n{ex.StackTrace}");
            }

        }
        /// <summary>
        /// 宠物管理
        /// </summary>
        

        #endregion

        private void button1_Click(object sender, EventArgs e)
        {
            //_olaService = new OLAService(); // 初始化 OLA 服务
        }
    }
}