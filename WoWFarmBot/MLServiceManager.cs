using System;
using System.IO;
using System.Threading.Tasks;
using OpenCvSharp;

// 解决 Point 命名冲突
using CvPoint = OpenCvSharp.Point;

namespace WoWFarmBot
{
    /// <summary>
    /// ML 服务管理器 - 集中管理所有 ML.NET 功能
    /// </summary>
    public class MLServiceManager
    {
        private static MLServiceManager _instance;
        private static readonly object _lock = new object();

        public static MLServiceManager Instance
        {
            get
            {
                if (_instance == null)
                {
                    lock (_lock)
                    {
                        if (_instance == null)
                        {
                            _instance = new MLServiceManager();
                        }
                    }
                }
                return _instance;
            }
        }

        public GameBehaviorPredictor BehaviorPredictor { get; private set; }
        public FishingFloatDetector FloatDetector { get; private set; }
        public CombatStateAnalyzer CombatAnalyzer { get; private set; }

        private readonly string _modelsPath;

        private MLServiceManager()
        {
            _modelsPath = Path.Combine(AppDomain.CurrentDomain.BaseDirectory, "MLModels");

            BehaviorPredictor = new GameBehaviorPredictor();
            FloatDetector = new FishingFloatDetector();
            CombatAnalyzer = new CombatStateAnalyzer();
        }

        /// <summary>
        /// 初始化 ML 服务
        /// </summary>
        public async Task InitializeAsync()
        {
            // 创建模型目录
            Directory.CreateDirectory(_modelsPath);

            // 尝试加载已保存的模型，如果没有则训练新模型
            await InitializeBehaviorPredictorAsync();
            await InitializeCombatAnalyzerAsync();
        }

        private async Task InitializeBehaviorPredictorAsync()
        {
            string modelPath = Path.Combine(_modelsPath, "game_behavior_model.zip");

            if (File.Exists(modelPath))
            {
                try
                {
                    BehaviorPredictor.LoadModel(modelPath);
                    Logger.AddLog("已加载游戏行为预测模型");
                }
                catch (Exception ex)
                {
                    Logger.AddLog($"加载行为模型失败: {ex.Message}");
                    await Task.Run(() => TrainBehaviorPredictor());
                }
            }
            else
            {
                await Task.Run(() => TrainBehaviorPredictor());
            }
        }

        private void TrainBehaviorPredictor()
        {
            try
            {
                BehaviorPredictor.LoadDefaultTrainingData();
                BehaviorPredictor.TrainModel();

                string modelPath = Path.Combine(_modelsPath, "game_behavior_model.zip");
                BehaviorPredictor.SaveModel(modelPath);

                Logger.AddLog("游戏行为预测模型训练完成");
                Logger.AddLog(BehaviorPredictor.GetTrainingDataStats());
            }
            catch (Exception ex)
            {
                Logger.AddLog($"训练行为模型失败: {ex.Message}");
            }
        }

        private async Task InitializeCombatAnalyzerAsync()
        {
            string modelPath = Path.Combine(_modelsPath, "combat_anomaly_model.zip");

            // 这里使用示例数据训练，实际应该从历史战斗记录中获取
            var trainingData = GenerateSampleCombatData();

            try
            {
                CombatAnalyzer.TrainAnomalyDetectionModel(trainingData);
                Logger.AddLog("战斗状态分析器初始化完成");
            }
            catch (Exception ex)
            {
                Logger.AddLog($"初始化战斗分析器失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 获取推荐的游戏行为
        /// </summary>
        public string GetRecommendedAction(float playerHealth, float playerMana,
            float enemyHealth, float distance, float targetCount, float healthPotionCount)
        {
            try
            {
                var prediction = BehaviorPredictor.PredictAction(
                    playerHealth, playerMana, enemyHealth,
                    distance, targetCount, healthPotionCount);

                return $"{prediction.PredictedAction} (置信度: {prediction.Confidence:F2})";
            }
            catch (Exception ex)
            {
                Logger.AddLog($"预测行为失败: {ex.Message}");
                return "无法预测";
            }
        }

        /// <summary>
        /// 检测屏幕上的浮漂位置
        /// </summary>
        public System.Drawing.Point? DetectFloatPosition(Mat screenImage, OpenCvSharp.Rect searchArea)
        {
            try
            {
                var point = FloatDetector.FindFloatInScreenRegion(screenImage, searchArea);
                if (point.HasValue)
                {
                    return new System.Drawing.Point(point.Value.X, point.Value.Y);
                }
                return null;
            }
            catch (Exception ex)
            {
                Logger.AddLog($"检测浮漂失败: {ex.Message}");
                return null;
            }
        }

        /// <summary>
        /// 记录战斗指标
        /// </summary>
        public void RecordCombatMetrics(float playerHealth, float enemyHealth,
            float dps, float hps, float manaPerSec, float distance,
            int targetCount, int buffCount, int debuffCount)
        {
            try
            {
                CombatAnalyzer.RecordCombatMetrics(new CombatStateAnalyzer.CombatMetrics
                {
                    PlayerHealth = playerHealth,
                    EnemyHealth = enemyHealth,
                    DamagePerSecond = dps,
                    HealingPerSecond = hps,
                    ManaConsumptionPerSecond = manaPerSec,
                    DistanceToEnemy = distance,
                    TargetCount = targetCount,
                    BuffCount = buffCount,
                    DebuffCount = debuffCount,
                    Timestamp = DateTime.Now
                });

                // 检测异常
                var anomaly = CombatAnalyzer.DetectAnomaly(new CombatStateAnalyzer.CombatMetrics
                {
                    PlayerHealth = playerHealth,
                    EnemyHealth = enemyHealth,
                    DamagePerSecond = dps,
                    HealingPerSecond = hps,
                    ManaConsumptionPerSecond = manaPerSec,
                    DistanceToEnemy = distance,
                    TargetCount = targetCount,
                    BuffCount = buffCount,
                    DebuffCount = debuffCount
                });

                if (anomaly.IsAnomaly)
                {
                    Logger.AddLog($"检测到战斗异常！分数: {anomaly.Score:F2}");
                    Logger.AddLog(CombatAnalyzer.GetCombatAdvice());
                }
            }
            catch (Exception ex)
            {
                Logger.AddLog($"记录战斗指标失败: {ex.Message}");
            }
        }

        /// <summary>
        /// 获取当前战斗状态
        /// </summary>
        public CombatStateAnalyzer.CombatState GetCombatState()
        {
            return CombatAnalyzer.AnalyzeCombatState();
        }

        /// <summary>
        /// 获取战斗建议
        /// </summary>
        public string GetCombatAdvice()
        {
            return CombatAnalyzer.GetCombatAdvice();
        }

        /// <summary>
        /// 检查是否需要治疗
        /// </summary>
        public bool ShouldUseHeal()
        {
            return CombatAnalyzer.ShouldUseHeal();
        }

        /// <summary>
        /// 生成示例战斗数据用于训练
        /// </summary>
        private System.Collections.Generic.List<CombatStateAnalyzer.CombatMetrics> GenerateSampleCombatData()
        {
            var data = new System.Collections.Generic.List<CombatStateAnalyzer.CombatMetrics>();

            var random = new Random();
            for (int i = 0; i < 50; i++)
            {
                data.Add(new CombatStateAnalyzer.CombatMetrics
                {
                    PlayerHealth = random.Next(50, 100),
                    EnemyHealth = random.Next(0, 100),
                    DamagePerSecond = (float)(random.NextDouble() * 100),
                    HealingPerSecond = (float)(random.NextDouble() * 50),
                    ManaConsumptionPerSecond = (float)(random.NextDouble() * 30),
                    DistanceToEnemy = random.Next(1, 20),
                    TargetCount = 1,
                    BuffCount = random.Next(0, 5),
                    DebuffCount = random.Next(0, 3)
                });
            }

            return data;
        }

        /// <summary>
        /// 保存所有模型
        /// </summary>
        public void SaveAllModels()
        {
            Directory.CreateDirectory(_modelsPath);

            try
            {
                string behaviorModelPath = Path.Combine(_modelsPath, "game_behavior_model.zip");
                BehaviorPredictor.SaveModel(behaviorModelPath);
                Logger.AddLog("游戏行为模型已保存");
            }
            catch (Exception ex)
            {
                Logger.AddLog($"保存行为模型失败: {ex.Message}");
            }

            try
            {
                string combatModelPath = Path.Combine(_modelsPath, "combat_anomaly_model.zip");
                CombatAnalyzer.SaveModel(combatModelPath);
                Logger.AddLog("战斗分析模型已保存");
            }
            catch (Exception ex)
            {
                Logger.AddLog($"保存战斗分析模型失败: {ex.Message}");
            }
        }
    }
}
