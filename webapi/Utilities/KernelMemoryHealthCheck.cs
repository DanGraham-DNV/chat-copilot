using Microsoft.Extensions.Diagnostics.HealthChecks;
using Microsoft.KernelMemory;

namespace CopilotChat.WebApi.Utilities;

/// <summary>
/// Health check for verifying Kernel Memory connectivity
/// </summary>
/// 
public class KernelMemoryHealthCheck : IHealthCheck
{
    private readonly IKernelMemory _memory;

    public KernelMemoryHealthCheck(IKernelMemory memory)
    {
        this._memory = memory;
    }

    public async Task<HealthCheckResult> CheckHealthAsync(HealthCheckContext context, CancellationToken cancellationToken = default)
    {
        try
        {
            // Try to perform a simple search operation to verify connectivity
            var result = await this._memory.SearchAsync("test", limit: 1, cancellationToken: cancellationToken);
            
            // If we get here, basic functionality is working
            return HealthCheckResult.Healthy("Kernel Memory is accessible");
        }
        catch (Exception ex)
        {
            return HealthCheckResult.Unhealthy("Failed to connect to Kernel Memory", ex);
        }
    }
}


