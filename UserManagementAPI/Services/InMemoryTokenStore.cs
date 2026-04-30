using System.Collections.Concurrent;
using System.Threading.Tasks;

namespace UserManagementAPI.Services
{
    // Simple in-memory token store that holds active JTIs. Cleared when app restarts.
    public class InMemoryTokenStore : ITokenStore
    {
        private readonly ConcurrentDictionary<string, byte> _store = new();

        public Task AddTokenAsync(string jti)
        {
            _store[jti] = 1;
            return Task.CompletedTask;
        }

        public Task<bool> IsValidAsync(string jti)
        {
            return Task.FromResult(_store.ContainsKey(jti));
        }

        public Task RevokeTokenAsync(string jti)
        {
            _store.TryRemove(jti, out _);
            return Task.CompletedTask;
        }

        public Task ClearAllAsync()
        {
            _store.Clear();
            return Task.CompletedTask;
        }
    }
}
