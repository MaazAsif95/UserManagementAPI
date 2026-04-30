using System;
using System.Collections.Concurrent;
using System.Collections.Generic;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using UserManagementAPI.Models;

namespace UserManagementAPI.Repositories
{
    public class InMemoryUserRepository : IUserRepository
    {
        private readonly ConcurrentDictionary<Guid, User> _store = new();

        public InMemoryUserRepository()
        {
            // Seed a sample user (username = sample.user@example.com, password = "password")
            var sample = new User
            {
                Id = Guid.NewGuid(),
                FirstName = "Sample",
                LastName = "User",
                Email = "sample.user@example.com",
                PasswordHash = ComputeHash("password"),
                CreatedAt = DateTime.UtcNow
            };
            _store[sample.Id] = sample;
        }

        public Task<IEnumerable<User>> GetAllAsync()
        {
            // Return a snapshot to avoid concurrent enumeration issues
            var snapshot = _store.Values.ToList().AsEnumerable();
            return Task.FromResult(snapshot);
        }

        public Task<User?> GetByIdAsync(Guid id)
        {
            _store.TryGetValue(id, out var u);
            return Task.FromResult(u);
        }

        public Task<User?> FindByEmailAsync(string email)
        {
            var user = _store.Values.FirstOrDefault(u => string.Equals(u.Email, email, StringComparison.OrdinalIgnoreCase));
            return Task.FromResult(user);
        }

        public Task<User> AddAsync(User user)
        {
            user.Id = Guid.NewGuid();
            user.CreatedAt = DateTime.UtcNow;
            _store[user.Id] = user;
            return Task.FromResult(user);
        }

        public Task<bool> UpdateAsync(User user)
        {
            if (!_store.ContainsKey(user.Id))
                return Task.FromResult(false);

            _store[user.Id] = user;
            return Task.FromResult(true);
        }

        public Task<bool> RemoveAsync(Guid id)
        {
            var removed = _store.TryRemove(id, out _);
            return Task.FromResult(removed);
        }

        private static string ComputeHash(string input)
        {
            using var sha = SHA256.Create();
            var bytes = Encoding.UTF8.GetBytes(input);
            var hash = sha.ComputeHash(bytes);
            return Convert.ToBase64String(hash);
        }
    }
}
