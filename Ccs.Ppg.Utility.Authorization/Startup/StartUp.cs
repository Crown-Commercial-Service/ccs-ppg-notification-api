using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Configuration;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Builder;
using  Ccs.Ppg.Utility.Authorization.Services;
using  Ccs.Ppg.Utility.Authorization.Repositories;

namespace  Ccs.Ppg.Utility.Authorization
{
    public static class StartUp
    {
        public static void AddAuthentication(this IServiceCollection services, IConfiguration config)
        {
            services.AddScoped<IOrganizationRepository, OrganizationRepository>();
            services.AddScoped<RequestContext>();
            services.AddScoped<IAuthService, AuthService>();
            services.AddSingleton<ITokenService, TokenService>();
            services.AddSingleton<IAuthorizationPolicyProvider, ClaimAuthorisationPolicyProvider>();
        }

        public static void ConfigureAuthorizationPipeline(this IApplicationBuilder app)
        {
            app.UseAuthentication();
            
            // The credential (token or api key) and the request context must be resolved before the
            // authorization policies are evaluated, otherwise the policies decide on an empty context.
            app.UseSessionAuthorization();
            app.UseOrganisationRequestContext();
            app.UseAuthorization();
        }
    }
}