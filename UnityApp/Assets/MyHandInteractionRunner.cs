using System.Collections;
using System.Collections.Generic;
using Mediapipe.Tasks.Vision.HandLandmarker;
using UnityEngine;

namespace Mediapipe.Unity.Sample.HandLandmarkDetection
{
    public class MyHandLandmarkerRunner : VisionTaskApiRunner<HandLandmarker>
    {
        private Experimental.TextureFramePool _textureFramePool;
        public HandLandmarkDetectionConfig config = new HandLandmarkDetectionConfig();

        protected override IEnumerator Run()
        {
            yield return AssetLoader.PrepareAssetAsync(config.ModelPath);

            // 这里的回调只需要处理数据传递，不再需要画线
            var options = config.GetHandLandmarkerOptions((HandLandmarkerOptions.ResultCallback)OnResult);
            taskApi = HandLandmarker.CreateFromOptions(options, GpuManager.GpuResources);

            var imageSource = ImageSourceProvider.ImageSource;
            yield return imageSource.Play();

            _textureFramePool = new Experimental.TextureFramePool(imageSource.textureWidth, imageSource.textureHeight, TextureFormat.RGBA32, 10);
            screen.Initialize(imageSource);

            while (true)
            {
                if (isPaused) yield return new WaitWhile(() => isPaused);
                if (!_textureFramePool.TryGetTextureFrame(out var textureFrame))
                {
                    yield return null;
                    continue;
                }

                // 使用 CPU 模式保证实时性
                textureFrame.ReadTextureOnCPU(imageSource.GetCurrentTexture(), imageSource.GetTransformationOptions().flipHorizontally, imageSource.GetTransformationOptions().flipVertically);
                var image = textureFrame.BuildCPUImage();

                taskApi.DetectAsync(image, GetCurrentTimestampMillisec());

                textureFrame.Release();
                yield return null;
            }
        }

        private void OnResult(HandLandmarkerResult result, Image image, long timestamp)
        {
            // 核心：直接把结果传给管理器，不再调用画线器
            if (result.handLandmarks != null)
            {
                var manager = Object.FindObjectOfType<HandTrackingManager>();
                if (manager != null) manager.ProcessLandmarks(result.handLandmarks);
            }
        }

        public override void Stop() { base.Stop(); _textureFramePool?.Dispose(); _textureFramePool = null; }
    }
}