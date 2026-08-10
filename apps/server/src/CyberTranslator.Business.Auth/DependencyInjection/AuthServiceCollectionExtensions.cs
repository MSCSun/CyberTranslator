using CyberTranslator.Business.Auth.Abstractions;
using CyberTranslator.Business.Auth.Options;
using CyberTranslator.Business.Auth.Services;
using Microsoft.Extensions.DependencyInjection;

namespace CyberTranslator.Business.Auth.DependencyInjection;

public static class AuthServiceCollectionExtensions
{
    public static IServiceCollection AddAuthBusiness(this IServiceCollection services)
    {
        services.AddOptions<FaceAuthOptions>()
            .BindConfiguration(FaceAuthOptions.SectionName);

        services.AddSingleton<SeetaFaceFeatureExtractor>();
        services.AddSingleton<IFaceFeatureExtractor>(sp => sp.GetRequiredService<SeetaFaceFeatureExtractor>());
        services.AddScoped<IFaceAuthService, FaceAuthService>();
        return services;
    }
}
