using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Diagnostics.HealthChecks;

namespace LearnHub.Api.Controllers;

/// <summary>Службовий endpoint перевірки стану застосунку та БД.</summary>
[ApiController]
[Route("health")]
[AllowAnonymous]
public sealed class HealthController(HealthCheckService healthChecks, TimeProvider clock) : ControllerBase
{
    /// <summary>Стан застосунку: 200 Healthy або 503, якщо БД недоступна.</summary>
    [HttpGet]
    public async Task<IActionResult> Get(CancellationToken ct)
    {
        var report = await healthChecks.CheckHealthAsync(ct);
        var body = new
        {
            status = report.Status.ToString(),
            timestampUtc = clock.GetUtcNow(),
            checks = report.Entries.ToDictionary(e => e.Key, e => e.Value.Status.ToString()),
        };

        return report.Status == HealthStatus.Healthy
            ? Ok(body)
            : StatusCode(StatusCodes.Status503ServiceUnavailable, body);
    }
}
