using System;
using System.Collections.Generic;
using Microsoft.ML;
using Microsoft.ML.Data;

namespace WoWFarmBot
{
    /// <summary>
    /// 游戏行为预测 - 使用 ML.NET 进行智能决策
    /// </summary>
    public class GameBehaviorPredictor
    {
        private MLContext _mlContext;
        private ITransformer _model;
        private PredictionEngine<GameBehaviorData, BehaviorPrediction> _predictionEngine;
        private List<GameBehaviorData> _trainingData;

        public GameBehaviorPredictor()
        {
            _mlContext = new MLContext(seed: 42);
            _trainingData = new List<GameBehaviorData>();
        }

        /// <summary>
        /// 游戏行为数据输入
        /// </summary>
        public class GameBehaviorData
        {
            [LoadColumn(0)]
            public float PlayerHealth { get; set; }

            [LoadColumn(1)]
            public float PlayerMana { get; set; }

            [LoadColumn(2)]
            public float EnemyHealth { get; set; }

            [LoadColumn(3)]
            public float Distance { get; set; }

            [LoadColumn(4)]
            public float TargetCount { get; set; }

            [LoadColumn(5)]
            public float HealthPotionCount { get; set; }

            [LoadColumn(6)]
            [ColumnName("Label")]
            public string RecommendedAction { get; set; }
        }

        /// <summary>
        /// 行为预测结果
        /// </summary>
        public class BehaviorPrediction
        {
            [ColumnName("PredictedLabel")]
            public string PredictedAction { get; set; }

            public float[] Score { get; set; }

            public float Confidence
            {
                get
                {
                    if (Score == null || Score.Length == 0) return 0;
                    return Score[0];
                }
            }
        }

        /// <summary>
        /// 添加训练数据样本
        /// </summary>
        public void AddTrainingSample(float playerHealth, float playerMana, float enemyHealth,
            float distance, float targetCount, float healthPotionCount, string action)
        {
            _trainingData.Add(new GameBehaviorData
            {
                PlayerHealth = playerHealth,
                PlayerMana = playerMana,
                EnemyHealth = enemyHealth,
                Distance = distance,
                TargetCount = targetCount,
                HealthPotionCount = healthPotionCount,
                RecommendedAction = action
            });
        }

        /// <summary>
        /// 训练模型
        /// </summary>
        public void TrainModel()
        {
            if (_trainingData.Count < 10)
            {
                throw new InvalidOperationException("训练数据太少，至少需要10个样本");
            }

            var trainingData = _mlContext.Data.LoadFromEnumerable(_trainingData);

            var pipeline = _mlContext.Transforms.Conversion.MapValueToKey("Label", "RecommendedAction")
                .Append(_mlContext.MulticlassClassification.Trainers.SdcaMaximumEntropy(
                    labelColumnName: "Label",
                    featureColumnName: "Features"))
                .Append(_mlContext.Transforms.Conversion.MapKeyToValue(
                    outputColumnName: "PredictedLabel",
                    inputColumnName: "PredictedLabel"));

            _model = pipeline.Fit(trainingData);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<
                GameBehaviorData, BehaviorPrediction>(_model);
        }

        /// <summary>
        /// 预测推荐动作
        /// </summary>
        public BehaviorPrediction PredictAction(float playerHealth, float playerMana,
            float enemyHealth, float distance, float targetCount, float healthPotionCount)
        {
            if (_predictionEngine == null)
            {
                throw new InvalidOperationException("模型未训练，请先调用 TrainModel()");
            }

            var inputData = new GameBehaviorData
            {
                PlayerHealth = playerHealth,
                PlayerMana = playerMana,
                EnemyHealth = enemyHealth,
                Distance = distance,
                TargetCount = targetCount,
                HealthPotionCount = healthPotionCount
            };

            return _predictionEngine.Predict(inputData);
        }

        /// <summary>
        /// 保存模型到文件
        /// </summary>
        public void SaveModel(string modelPath)
        {
            if (_model == null)
            {
                throw new InvalidOperationException("模型未训练，无法保存");
            }

            var trainingData = _mlContext.Data.LoadFromEnumerable(_trainingData);
            _mlContext.Model.Save(_model, trainingData.Schema, modelPath);
        }

        /// <summary>
        /// 从文件加载模型
        /// </summary>
        public void LoadModel(string modelPath)
        {
            _model = _mlContext.Model.Load(modelPath, out var modelInputSchema);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<
                GameBehaviorData, BehaviorPrediction>(_model);
        }

        /// <summary>
        /// 添加预定义的训练数据（战斗场景）
        /// </summary>
        public void LoadDefaultTrainingData()
        {
            // 逃跑场景 - 生命值低
            AddTrainingSample(10, 50, 100, 5, 1, 0, "Flee");
            AddTrainingSample(5, 30, 90, 3, 1, 1, "Flee");
            AddTrainingSample(15, 20, 80, 4, 1, 0, "Flee");

            // 喝药场景 - 生命值中等且有药
            AddTrainingSample(40, 60, 70, 10, 1, 3, "UseHealthPotion");
            AddTrainingSample(35, 80, 60, 8, 1, 2, "UseHealthPotion");

            // 进攻场景 - 优势明显
            AddTrainingSample(100, 90, 30, 5, 1, 2, "Attack");
            AddTrainingSample(90, 80, 20, 6, 1, 1, "Attack");
            AddTrainingSample(80, 85, 25, 4, 1, 3, "Attack");

            // 防御场景 - 势均力敌
            AddTrainingSample(60, 50, 60, 8, 1, 1, "Defend");
            AddTrainingSample(55, 45, 55, 7, 1, 2, "Defend");

            // 钓鱼场景 - 适合钓鱼
            AddTrainingSample(100, 100, 0, 0, 0, 5, "Fish");
            AddTrainingSample(95, 95, 0, 0, 0, 3, "Fish");
        }

        /// <summary>
        /// 获取训练数据统计
        /// </summary>
        public string GetTrainingDataStats()
        {
            var stats = new Dictionary<string, int>();
            foreach (var data in _trainingData)
            {
                if (stats.ContainsKey(data.RecommendedAction))
                {
                    stats[data.RecommendedAction]++;
                }
                else
                {
                    stats[data.RecommendedAction] = 1;
                }
            }

            var result = $"训练数据总数: {_trainingData.Count}\n";
            foreach (var kvp in stats)
            {
                result += $"  {kvp.Key}: {kvp.Value} 条\n";
            }
            return result;
        }
    }
}
