using CyberTranslator.Business.Auth.Abstractions;
using CyberTranslator.Business.Auth.Options;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using SeetaFace6Onnx.Predictors;
using SkiaSharp;

namespace CyberTranslator.Business.Auth.Services;

public sealed class SeetaFaceFeatureExtractor : IFaceFeatureExtractor, IDisposable
{
    private readonly FaceAuthOptions _options;
    private readonly ILogger<SeetaFaceFeatureExtractor> _logger;
    private readonly object _gate = new();
    private readonly FaceDetector _detector;
    private readonly FaceLandmarker _landmarker;
    private readonly FaceRecognizer _recognizer;
    private bool _disposed;

    public SeetaFaceFeatureExtractor(
        IOptions<FaceAuthOptions> options,
        ILogger<SeetaFaceFeatureExtractor> logger)
    {
        _options = options.Value;
        _logger = logger;
        _detector = new FaceDetector();
        _landmarker = new FaceLandmarker();
        _recognizer = new FaceRecognizer();
        _logger.LogInformation(
            "SeetaFace6Onnx initialized. FeatureSize={FeatureSize}, Threshold={Threshold}",
            _recognizer.FeatureSize,
            _recognizer.Config.Threshold);
    }

    public FaceFeatureExtractResult Extract(byte[] imageBytes)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        ArgumentNullException.ThrowIfNull(imageBytes);
        if (imageBytes.Length == 0)
        {
            throw new InvalidOperationException("图片数据为空。");
        }

        using var bitmap = SKBitmap.Decode(imageBytes)
            ?? throw new InvalidOperationException("无法解析图片，请使用 JPEG/PNG。");

        lock (_gate)
        {
            var faces = _detector.Detect(bitmap);
            if (faces.Length == 0)
            {
                throw new InvalidOperationException("未检测到人脸，请正对摄像头并保证光线充足。");
            }

            if (faces.Length > 1)
            {
                throw new InvalidOperationException("检测到多张人脸，请保证画面中只有本人。");
            }

            var face = faces[0];
            if (face.Score < _options.MinDetectionScore)
            {
                throw new InvalidOperationException("人脸不够清晰，请靠近摄像头后重试。");
            }

            var points = _landmarker.Mark(bitmap, face);
            var embedding = _recognizer.Extract(bitmap, points);
            return new FaceFeatureExtractResult(
                embedding,
                face.Score,
                _recognizer.Config.Threshold);
        }
    }

    public bool IsSamePerson(float[] left, float[] right)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            return _recognizer.IsSelf(left, right);
        }
    }

    public float Compare(float[] left, float[] right)
    {
        ObjectDisposedException.ThrowIf(_disposed, this);
        lock (_gate)
        {
            return _recognizer.Compare(left, right);
        }
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _detector.Dispose();
        _landmarker.Dispose();
        _recognizer.Dispose();
    }
}
