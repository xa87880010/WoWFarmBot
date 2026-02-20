using System;
using System.Collections.Generic;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace WoWFarmBot
{
    /// <summary>
    /// 战斗状态分析器 - 使用 ML.NET 进行异常检测
    /// </summary>
    public class CombatStateAnalyzer
    {
        private MLContext _mlContext;
        private ITransformer _anomalyDetectionModel;
        private PredictionEngine<CombatMetrics, CombatAnomalyPrediction> _anomalyPredictor;
        private Queue<CombatMetrics> _metricsHistory;

        public CombatStateAnalyzer()
        {
            _mlContext = new MLContext(seed: 42);
            _metricsHistory = new Queue<CombatMetrics>();
        }

        /// <summary>
        /// 战斗指标数据
        /// </summary>
        public class CombatMetrics
        {
            [LoadColumn(0)]
            public float PlayerHealth { get; set; }

            [LoadColumn(1)]
            public float EnemyHealth { get; set; }

            [LoadColumn(2)]
            public float DamagePerSecond { get; set; }

            [LoadColumn(3)]
            public float HealingPerSecond { get; set; }

            [LoadColumn(4)]
            public float ManaConsumptionPerSecond { get; set; }

            [LoadColumn(5)]
            public float DistanceToEnemy { get; set; }

            [LoadColumn(6)]
            public float TargetCount { get; set; }

            [LoadColumn(7)]
            public float BuffCount { get; set; }

            [LoadColumn(8)]
            public float DebuffCount { get; set; }

            public DateTime Timestamp { get; set; }
        }

        /// <summary>
        /// 异常检测结果
        /// </summary>
        public class CombatAnomalyPrediction
        {
            [ColumnName("PredictedLabel")]
            public bool IsAnomaly { get; set; }

            public float Score { get; set; }
        }

        /// <summary>
        /// 战斗状态类型
        /// </summary>
        public enum CombatState
        {
            Normal,
            Danger,
            Aggressive,
            Defensive,
            Panic
        }

        /// <summary>
        /// 添加战斗指标记录
        /// </summary>
        public void RecordCombatMetrics(CombatMetrics metrics)
        {
            metrics.Timestamp = DateTime.Now;
            _metricsHistory.Enqueue(metrics);

            // 只保留最近 100 条记录
            while (_metricsHistory.Count > 100)
            {
                _metricsHistory.Dequeue();
            }
        }

        /// <summary>
        /// 训练异常检测模型
        /// </summary>
        public void TrainAnomalyDetectionModel(List<CombatMetrics> normalCombatData)
        {
            if (normalCombatData.Count < 20)
            {
                throw new InvalidOperationException("正常战斗数据太少，至少需要20个样本");
            }

            var trainingData = _mlContext.Data.LoadFromEnumerable(normalCombatData);

            var pipeline = _mlContext.Transforms.Concatenate("Features",
                    nameof(CombatMetrics.PlayerHealth),
                    nameof(CombatMetrics.EnemyHealth),
                    nameof(CombatMetrics.DamagePerSecond),
                    nameof(CombatMetrics.HealingPerSecond),
                    nameof(CombatMetrics.ManaConsumptionPerSecond),
                    nameof(CombatMetrics.DistanceToEnemy),
                    nameof(CombatMetrics.TargetCount),
                    nameof(CombatMetrics.BuffCount),
                    nameof(CombatMetrics.DebuffCount))
                .Append(_mlContext.AnomalyDetection.Trainers.RandomizedPca(
                    featureColumnName: "Features",
                    rank: 5));

            _anomalyDetectionModel = pipeline.Fit(trainingData);
            _anomalyPredictor = _mlContext.Model.CreatePredictionEngine<
                CombatMetrics, CombatAnomalyPrediction>(_anomalyDetectionModel);
        }

        /// <summary>
        /// 检测是否为异常状态
        /// </summary>
        public CombatAnomalyPrediction DetectAnomaly(CombatMetrics metrics)
        {
            if (_anomalyPredictor == null)
            {
                // 如果没有训练模型，返回默认值
                return new CombatAnomalyPrediction { IsAnomaly = false, Score = 0 };
            }

            return _anomalyPredictor.Predict(metrics);
        }

        /// <summary>
        /// 分析当前战斗状态
        /// </summary>
        public CombatState AnalyzeCombatState()
        {
            if (_metricsHistory.Count == 0)
                return CombatState.Normal;

            var current = _metricsHistory.ToArray()[_metricsHistory.Count - 1];

            // 基于规则的简单分类（可以替换为 ML.NET 多分类模型）
            float healthRatio = current.PlayerHealth / 100f;

            if (healthRatio < 0.2f)
            {
                return CombatState.Panic;
            }
            else if (healthRatio < 0.4f || current.DamagePerSecond > current.HealingPerSecond * 1.5f)
            {
                return CombatState.Danger;
            }
            else if (current.EnemyHealth < 30f && current.DamagePerSecond > 50f)
            {
                return CombatState.Aggressive;
            }
            else if (current.HealingPerSecond > current.DamagePerSecond)
            {
                return CombatState.Defensive;
            }
            else
            {
                return CombatState.Normal;
            }
        }

        /// <summary>
        /// 获取战斗建议
        /// </summary>
        public string GetCombatAdvice()
        {
            var state = AnalyzeCombatState();
            return state switch
            {
                CombatState.Normal => "保持当前战斗策略，继续进攻",
                CombatState.Danger => "注意生命值，考虑使用治疗技能或药品",
                CombatState.Aggressive => "敌人虚弱，全力输出争取快速击杀",
                CombatState.Defensive => "保持防御姿态，等待敌人攻击后再反击",
                CombatState.Panic => "立即使用紧急治疗或撤退！",
                _ => "未知状态"
            };
        }

        /// <summary>
        /// 获取 DPS（每秒伤害）统计
        /// </summary>
        public (float AvgDPS, float MaxDPS, float MinDPS) GetDPSStatistics()
        {
            if (_metricsHistory.Count == 0)
                return (0, 0, 0);

            float sum = 0, max = 0, min = float.MaxValue;

            foreach (var metrics in _metricsHistory)
            {
                sum += metrics.DamagePerSecond;
                if (metrics.DamagePerSecond > max) max = metrics.DamagePerSecond;
                if (metrics.DamagePerSecond < min) min = metrics.DamagePerSecond;
            }

            return (
                sum / _metricsHistory.Count,
                max,
                min == float.MaxValue ? 0 : min
            );
        }

        /// <summary>
        /// 检测是否需要使用治疗技能
        /// </summary>
        public bool ShouldUseHeal()
        {
            if (_metricsHistory.Count < 2)
                return false;

            var current = _metricsHistory.ToArray()[_metricsHistory.Count - 1];
            var previous = _metricsHistory.ToArray()[_metricsHistory.Count - 2];

            // 生命值下降超过阈值
            float healthDrop = previous.PlayerHealth - current.PlayerHealth;
            float timeDiff = (float)(current.Timestamp - previous.Timestamp).TotalSeconds;

            if (healthDrop / timeDiff > 10f)  // 每秒掉血超过10
            {
                return true;
            }

            // 生命值过低
            if (current.PlayerHealth < 30f)
            {
                return true;
            }

            return false;
        }

        /// <summary>
        /// 保存模型
        /// </summary>
        public void SaveModel(string modelPath)
        {
            if (_anomalyDetectionModel == null)
            {
                throw new InvalidOperationException("模型未训练，无法保存");
            }

            var dummyData = _mlContext.Data.LoadFromEnumerable(new[]
            {
                new CombatMetrics
                {
                    PlayerHealth = 100, EnemyHealth = 100, DamagePerSecond = 0,
                    HealingPerSecond = 0, ManaConsumptionPerSecond = 0,
                    DistanceToEnemy = 10, TargetCount = 1,
                    BuffCount = 0, DebuffCount = 0
                }
            });
            _mlContext.Model.Save(_anomalyDetectionModel, dummyData.Schema, modelPath);
        }

        /// <summary>
        /// 加载模型
        /// </summary>
        public void LoadModel(string modelPath)
        {
            _anomalyDetectionModel = _mlContext.Model.Load(modelPath, out var schema);
            _anomalyPredictor = _mlContext.Model.CreatePredictionEngine<
                CombatMetrics, CombatAnomalyPrediction>(_anomalyDetectionModel);
        }
    }
}
