using System.Collections.Concurrent;
using Microsoft.Extensions.Caching.Distributed;

namespace IntegrationHub.Connectors.Salesforce.Tests.Authentication;

// Cache distribuído que só anota cada chamada, com o método e a chave, e nunca guarda nada.
public sealed class CacheDistribuidoFalso : IDistributedCache
{
    private readonly ConcurrentQueue<string> _chamadas = new();

    public IReadOnlyCollection<string> Chamadas => _chamadas;

    public byte[]? Get(string key) => Anotar<byte[]?>(nameof(Get), key, null);

    public Task<byte[]?> GetAsync(string key, CancellationToken token = default) =>
        Task.FromResult(Anotar<byte[]?>(nameof(GetAsync), key, null));

    public void Set(string key, byte[] value, DistributedCacheEntryOptions options) => Anotar(nameof(Set), key, 0);

    public Task SetAsync(string key, byte[] value, DistributedCacheEntryOptions options, CancellationToken token = default) =>
        Task.FromResult(Anotar(nameof(SetAsync), key, 0));

    public void Refresh(string key) => Anotar(nameof(Refresh), key, 0);

    public Task RefreshAsync(string key, CancellationToken token = default) => Task.FromResult(Anotar(nameof(RefreshAsync), key, 0));

    public void Remove(string key) => Anotar(nameof(Remove), key, 0);

    public Task RemoveAsync(string key, CancellationToken token = default) => Task.FromResult(Anotar(nameof(RemoveAsync), key, 0));

    private T Anotar<T>(string metodo, string chave, T resultado)
    {
        _chamadas.Enqueue($"{metodo} {chave}");
        return resultado;
    }
}
