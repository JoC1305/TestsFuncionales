using System.Diagnostics;
using MediatR;
using Microsoft.Extensions.Logging;

namespace Api.Infrastructure.Behaviors;

public class TimerBehavior<TRequest, TResponse> : IPipelineBehavior<TRequest, TResponse>
    where TRequest : notnull
{
    private readonly ILogger<TimerBehavior<TRequest, TResponse>> _logger;
    private const int ThresholdMs = 500; // Umbral de advertencia en milisegundos

    public TimerBehavior(ILogger<TimerBehavior<TRequest, TResponse>> logger)
    {
        _logger = logger;
    }

    public async Task<TResponse> Handle(
        TRequest request,
        RequestHandlerDelegate<TResponse> next,
        CancellationToken cancellationToken
    )
    {
        var requestName = typeof(TRequest).Name;
        var stopwatch = Stopwatch.StartNew();

        try
        {
            return await next();
        }
        finally
        {
            stopwatch.Stop();
            var elapsedMs = stopwatch.ElapsedMilliseconds;

            _logger.LogInformation("Request {RequestName} execution took {ElapsedMs} ms", requestName, elapsedMs);

            if (elapsedMs > ThresholdMs)
            {
                _logger.LogWarning(
                    "Slow Running Request: {RequestName} took {ElapsedMs} ms (exceeded threshold of {ThresholdMs} ms)",
                    requestName,
                    elapsedMs,
                    ThresholdMs
                );
            }
        }
    }
}
