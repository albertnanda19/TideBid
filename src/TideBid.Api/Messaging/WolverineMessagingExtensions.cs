using System.Data.Common;
using Microsoft.AspNetCore.Builder;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using OpenTelemetry.Trace;
using TideBid.Api.Persistence;
using Wolverine;
using Wolverine.ErrorHandling;
using Wolverine.RabbitMQ;

namespace TideBid.Api.Messaging;

internal static class WolverineMessagingExtensions
{
    public static WebApplicationBuilder AddApiMessaging(this WebApplicationBuilder builder, IConfiguration configuration)
    {
        ArgumentNullException.ThrowIfNull(builder);
        ArgumentNullException.ThrowIfNull(configuration);

        _ = InfrastructureConnectionNames.GetRequired(configuration, InfrastructureConnectionNames.RabbitMq);

        builder.Services.AddOptions<MessagingOptions>()
            .BindConfiguration(MessagingOptions.SectionName)
            .Validate(
                options => options.RetryDelayMilliseconds is { Length: >= 1 } && options.RetryDelayMilliseconds.All(milliseconds => milliseconds is >= 1 and <= 60000),
                "Messaging:RetryDelayMilliseconds must contain at least one delay between 1 and 60000 milliseconds.")
            .ValidateOnStart();

        builder.Services.AddOpenTelemetry().WithTracing(tracing => tracing.AddSource("Wolverine"));

        builder.Host.UseWolverine(options =>
        {
            options.Policies.AutoApplyTransactions();
            options.Policies.UseDurableLocalQueues();

            var messagingOptions = configuration.GetSection(MessagingOptions.SectionName).Get<MessagingOptions>() ?? new MessagingOptions();
            var retryDelays = messagingOptions.RetryDelayMilliseconds.Select(milliseconds => TimeSpan.FromMilliseconds(milliseconds)).ToArray();

            options.Policies.OnException<DbException>()
                .RetryWithCooldown(retryDelays)
                .WithFullJitter()
                .Then.MoveToErrorQueue();
            options.Policies.OnException<TimeoutException>()
                .RetryWithCooldown(retryDelays)
                .WithFullJitter()
                .Then.MoveToErrorQueue();
            options.Policies.OnException<Exception>()
                .RetryWithCooldown(retryDelays)
                .WithFullJitter()
                .Then.MoveToErrorQueue();

            options.UseRabbitMqUsingNamedConnection(InfrastructureConnectionNames.RabbitMq)
                .AutoProvision()
                .EnableDeadLetterQueueRecovery();
        });

        return builder;
    }
}
