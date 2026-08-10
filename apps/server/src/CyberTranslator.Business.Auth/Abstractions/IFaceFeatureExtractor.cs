namespace CyberTranslator.Business.Auth.Abstractions;

public interface IFaceFeatureExtractor
{
    FaceFeatureExtractResult Extract(byte[] imageBytes);
    bool IsSamePerson(float[] left, float[] right);
    float Compare(float[] left, float[] right);
}
