using System;
using System.Collections.Generic;
using System.Drawing;
using Microsoft.ML;
using Microsoft.ML.Data;
using OpenCvSharp;

// 解决 Point 命名冲突
using CvPoint = OpenCvSharp.Point;

namespace WoWFarmBot
{
    /// <summary>
    /// 使用 ML.NET + OpenCV 进行钓鱼浮漂检测
    /// </summary>
    public class FishingFloatDetector
    {
        private MLContext _mlContext;
        private ITransformer _model;
        private PredictionEngine<FloatImageData, FloatPrediction> _predictionEngine;

        // 浮漂的典型颜色范围（HSV）
        private readonly Scalar _lowerColor = new Scalar(0, 100, 100);  // 橙红色下限
        private readonly Scalar _upperColor = new Scalar(20, 255, 255); // 橙红色上限

        public FishingFloatDetector()
        {
            _mlContext = new MLContext(seed: 42);
        }

        /// <summary>
        /// 浮漂图像数据
        /// </summary>
        public class FloatImageData
        {
            [LoadColumn(0)]
            public float MeanRed { get; set; }

            [LoadColumn(1)]
            public float MeanGreen { get; set; }

            [LoadColumn(2)]
            public float MeanBlue { get; set; }

            [LoadColumn(3)]
            public float EdgeDensity { get; set; }

            [LoadColumn(4)]
            public float Brightness { get; set; }

            [LoadColumn(5)]
            public float RedToGreenRatio { get; set; }

            [LoadColumn(6)]
            [ColumnName("Label")]
            public bool IsFloat { get; set; }
        }

        /// <summary>
        /// 浮漂检测结果
        /// </summary>
        public class FloatPrediction
        {
            [ColumnName("PredictedLabel")]
            public bool PredictedIsFloat { get; set; }

            public float Score { get; set; }

            public float Probability
            {
                get
                {
                    return Score;
                }
            }
        }

        /// <summary>
        /// 从图像提取特征
        /// </summary>
        public FloatImageData ExtractFeatures(Mat image)
        {
            if (image == null || image.Empty())
                throw new ArgumentException("图像不能为空");

            // 转换为 RGB
            var rgbImage = image.CvtColor(ColorConversionCodes.BGR2RGB);

            // 计算平均颜色
            var meanColor = Cv2.Mean(rgbImage);
            float meanRed = (float)meanColor.Val0;
            float meanGreen = (float)meanColor.Val1;
            float meanBlue = (float)meanColor.Val2;

            // 计算边缘密度
            var gray = image.CvtColor(ColorConversionCodes.BGR2GRAY);
            var edges = gray.Canny(50, 150);
            int edgePixels = Cv2.CountNonZero(edges);
            float edgeDensity = (float)edgePixels / (image.Width * image.Height);

            // 计算亮度
            float brightness = (float)meanColor.Val2;

            // 计算红绿比率
            float redToGreenRatio = meanGreen > 0 ? meanRed / meanGreen : meanRed;

            return new FloatImageData
            {
                MeanRed = meanRed,
                MeanGreen = meanGreen,
                MeanBlue = meanBlue,
                EdgeDensity = edgeDensity,
                Brightness = brightness,
                RedToGreenRatio = redToGreenRatio
            };
        }

        /// <summary>
        /// 训练模型（需要准备正负样本）
        /// </summary>
        public void TrainModel(List<FloatImageData> trainingData)
        {
            if (trainingData.Count < 10)
            {
                throw new InvalidOperationException("训练数据太少，至少需要10个样本");
            }

            var data = _mlContext.Data.LoadFromEnumerable(trainingData);

            var pipeline = _mlContext.Transforms.Concatenate("Features",
                    nameof(FloatImageData.MeanRed),
                    nameof(FloatImageData.MeanGreen),
                    nameof(FloatImageData.MeanBlue),
                    nameof(FloatImageData.EdgeDensity),
                    nameof(FloatImageData.Brightness),
                    nameof(FloatImageData.RedToGreenRatio))
                .Append(_mlContext.BinaryClassification.Trainers.SdcaLogisticRegression(
                    labelColumnName: "Label",
                    featureColumnName: "Features",
                    maximumNumberOfIterations: 100));

            _model = pipeline.Fit(data);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<
                FloatImageData, FloatPrediction>(_model);
        }

        /// <summary>
        /// 检测图像是否包含浮漂
        /// </summary>
        public FloatPrediction DetectFloat(Mat image)
        {
            if (_predictionEngine == null)
            {
                // 如果没有训练模型，使用简单的颜色匹配
                return DetectFloatByColor(image);
            }

            var features = ExtractFeatures(image);
            return _predictionEngine.Predict(features);
        }

        /// <summary>
        /// 使用颜色匹配检测浮漂（后备方法）
        /// </summary>
        private FloatPrediction DetectFloatByColor(Mat image)
        {
            var hsvImage = image.CvtColor(ColorConversionCodes.BGR2HSV);
            var mask = hsvImage.InRange(_lowerColor, _upperColor);
            int redPixelCount = Cv2.CountNonZero(mask);
            int totalPixels = image.Width * image.Height;
            float redRatio = (float)redPixelCount / totalPixels;

            return new FloatPrediction
            {
                PredictedIsFloat = redRatio > 0.1f,  // 红色像素占比超过10%
                Score = redRatio
            };
        }

        /// <summary>
        /// 在屏幕区域中查找浮漂
        /// </summary>
        public CvPoint? FindFloatInScreenRegion(Mat screenImage, Rect searchRegion,
            int stepX = 5, int stepY = 5)
        {
            // 裁剪搜索区域
            var roi = new Mat(screenImage, searchRegion);

            // 使用滑动窗口检测
            int windowSize = 20;
            float maxConfidence = 0;
            CvPoint? bestPosition = null;

            for (int y = 0; y < roi.Height - windowSize; y += stepY)
            {
                for (int x = 0; x < roi.Width - windowSize; x += stepX)
                {
                    var window = roi[new Rect(x, y, windowSize, windowSize)];
                    var prediction = DetectFloat(window);

                    if (prediction.PredictedIsFloat && prediction.Probability > maxConfidence)
                    {
                        maxConfidence = prediction.Probability;
                        bestPosition = new CvPoint(
                            searchRegion.X + x + windowSize / 2,
                            searchRegion.Y + y + windowSize / 2
                        );
                    }
                }
            }

            return bestPosition;
        }

        /// <summary>
        /// 检测浮漂状态变化（用于判断浮漂是否跳动）
        /// </summary>
        public enum FloatState
        {
            Idle,       // 静止
            Bobbing,    // 跳动
            Sunk        // 下沉
        }

        public FloatState DetectFloatState(Mat currentImage, CvPoint floatPosition,
            Mat previousImage = null)
        {
            var floatRegion = new Rect(
                floatPosition.X - 15,
                floatPosition.Y - 15,
                30,
                30
            );

            var currentRoi = new Mat(currentImage, floatRegion);

            if (previousImage != null)
            {
                var previousRoi = new Mat(previousImage, floatRegion);

                // 计算两个图像的差异
                var diff = new Mat();
                Cv2.Absdiff(currentRoi, previousRoi, diff);
                Cv2.CvtColor(diff, diff, ColorConversionCodes.BGR2GRAY);
                double meanDiff = Cv2.Mean(diff).Val0;

                // 如果差异很大，说明浮漂在跳动
                if (meanDiff > 30)
                {
                    return FloatState.Bobbing;
                }
                else if (meanDiff < 5)
                {
                    return FloatState.Idle;
                }
                else
                {
                    return FloatState.Sunk;
                }
            }

            return FloatState.Idle;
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

            var dummyData = _mlContext.Data.LoadFromEnumerable(new[]
            {
                new FloatImageData
                {
                    MeanRed = 0, MeanGreen = 0, MeanBlue = 0,
                    EdgeDensity = 0, Brightness = 0,
                    RedToGreenRatio = 0, IsFloat = false
                }
            });
            _mlContext.Model.Save(_model, dummyData.Schema, modelPath);
        }

        /// <summary>
        /// 从文件加载模型
        /// </summary>
        public void LoadModel(string modelPath)
        {
            _model = _mlContext.Model.Load(modelPath, out var schema);
            _predictionEngine = _mlContext.Model.CreatePredictionEngine<
                FloatImageData, FloatPrediction>(_model);
        }
    }
}
