using Microsoft.Extensions.DependencyInjection;

namespace Comments.Application.Comments.Events;

public class ServiceProviderEventPublisher : IEventPublisher
{
    private readonly IServiceProvider _serviceProvider;

    public ServiceProviderEventPublisher(IServiceProvider serviceProvider)
    {
        _serviceProvider = serviceProvider;
    }

    public async Task PublishAsync<TEvent>(TEvent domainEvent, CancellationToken cancellationToken = default)
    {
        var handlers = _serviceProvider.GetServices<IEventHandler<TEvent>>();
        foreach (var handler in handlers)
        {
            await handler.HandleAsync(domainEvent, cancellationToken);
        }
    }
}
