using Microsoft.AspNetCore.Authorization;
using NSwag;
using NSwag.Generation.AspNetCore;
using NSwag.Generation.Processors;
using NSwag.Generation.Processors.Contexts;
using WebApi.Endpoints.Security;

namespace WebApi.Endpoints.OpenApi;

internal sealed class AuthenticationOperationProcessor : IOperationProcessor
{
    public bool Process(OperationProcessorContext context)
    {
        var metadata = ((AspNetCoreOperationProcessorContext)context).ApiDescription.ActionDescriptor.EndpointMetadata;
        if (metadata.OfType<IAllowAnonymous>().Any())
        {
            return true;
        }

        var authorization = metadata.OfType<IAuthorizeData>().ToArray();
        if (authorization.Length > 0)
        {
            var scheme = authorization.Any(data => data.AuthenticationSchemes == AuthEndpoints.Scheme)
                ? AuthEndpoints.Scheme
                : ApiKeyAuthenticationDefaults.AuthenticationScheme;
            context.OperationDescription.Operation.Security ??= [];
            context.OperationDescription.Operation.Security.Add(new OpenApiSecurityRequirement { [scheme] = [] });
        }

        return true;
    }
}
