using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Caching.Memory;
using Microsoft.Extensions.Logging;
using UserManagementAPI.Dtos;
using UserManagementAPI.Models;
using UserManagementAPI.Repositories;

namespace UserManagementAPI.Controllers
{
    [ApiController]
    [Route("api")]
    [Authorize]
    public class UsersController : ControllerBase
    {
        private readonly IUserRepository _repo;
        private readonly IMemoryCache _cache;
        private readonly ILogger<UsersController> _logger;

        public UsersController(IUserRepository repo, IMemoryCache cache, ILogger<UsersController> logger)
        {
            _repo = repo;
            _cache = cache;
            _logger = logger;
        }

        // GET: /api/getall?page=1&pageSize=50
        [HttpGet("getall", Name = "GetUsers")]
        public async Task<ActionResult<IEnumerable<UserDto>>> GetAll([FromQuery] int page = 1, [FromQuery] int pageSize = 50)
        {
            try
            {
                if (page <= 0) page = 1;
                if (pageSize <= 0) pageSize = 50;
                if (pageSize > 1000) pageSize = 1000; // protect against huge requests

                var cacheKey = $"users:page={page}:size={pageSize}";
                if (_cache.TryGetValue(cacheKey, out List<UserDto>? cached))
                {
                    // still set headers from cached list total info
                    if (_cache.TryGetValue(cacheKey + ":total", out int total))
                    {
                        Response.Headers["X-Total-Count"] = total.ToString();
                        Response.Headers["X-Page"] = page.ToString();
                        Response.Headers["X-Page-Size"] = pageSize.ToString();
                    }

                    return Ok(cached);
                }

                var all = await _repo.GetAllAsync();

                // materialize and page
                var list = all.Select(MapToDto).ToList();
                var paged = list.Skip((page - 1) * pageSize).Take(pageSize).ToList();

                // include simple paging metadata via headers
                Response.Headers["X-Total-Count"] = list.Count.ToString();
                Response.Headers["X-Page"] = page.ToString();
                Response.Headers["X-Page-Size"] = pageSize.ToString();

                // cache the paged result and total count for a short period
                var cacheEntryOptions = new MemoryCacheEntryOptions().SetAbsoluteExpiration(TimeSpan.FromSeconds(30));
                _cache.Set(cacheKey, paged, cacheEntryOptions);
                _cache.Set(cacheKey + ":total", list.Count, cacheEntryOptions);

                return Ok(paged);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while getting users (page={page}, pageSize={pageSize})", page, pageSize);
                return Problem(detail: "An unexpected error occurred while retrieving users.", statusCode: 500);
            }
        }

        // GET: /api/get/{id}
        [HttpGet("get/{id:guid}", Name = "GetUserById")]
        public async Task<ActionResult<UserDto>> GetById(Guid id)
        {
            try
            {
                var user = await _repo.GetByIdAsync(id);
                if (user == null) return NotFound(new { Message = "User not found", UserId = id });
                return Ok(MapToDto(user));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while getting user by id {UserId}", id);
                return Problem(detail: "An unexpected error occurred while retrieving the user.", statusCode: 500);
            }
        }

        // POST: /api/create
        [AllowAnonymous]
        [HttpPost("create", Name = "CreateUser")]
        public async Task<ActionResult<UserDto>> Create([FromBody] CreateUserDto dto)
        {
            try
            {
                if (dto == null) return BadRequest(new { Message = "Request body is required" });

                // Validate DataAnnotations
                if (!TryValidateModel(dto)) return ValidationProblem(ModelState);

                // Additional whitespace-only checks
                if (string.IsNullOrWhiteSpace(dto.FirstName))
                    ModelState.AddModelError(nameof(dto.FirstName), "FirstName cannot be empty or whitespace");
                if (string.IsNullOrWhiteSpace(dto.LastName))
                    ModelState.AddModelError(nameof(dto.LastName), "LastName cannot be empty or whitespace");

                if (!ModelState.IsValid) return ValidationProblem(ModelState);

                // Check for duplicate email
                var existingByEmail = await _repo.FindByEmailAsync(dto.Email.Trim());
                if (existingByEmail is not null)
                {
                    return Conflict(new { Message = "Email already in use", Email = dto.Email });
                }

                var user = new User
                {
                    FirstName = dto.FirstName.Trim(),
                    LastName = dto.LastName.Trim(),
                    Email = dto.Email.Trim(),
                    PasswordHash = ComputeHash(dto.Password)
                };

                var created = await _repo.AddAsync(user);
                var resultDto = MapToDto(created);

                // Invalidate cached pages after create
                InvalidateUserCache();

                return CreatedAtRoute("GetUserById", new { id = resultDto.Id }, resultDto);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while creating a user");
                return Problem(detail: "An unexpected error occurred while creating the user.", statusCode: 500);
            }
        }

        // PATCH: /api/update/{id}
        // Accepts a partial UpdateUserDto; only non-null fields are applied.
        [HttpPatch("update/{id:guid}", Name = "UpdateUser")]
        public async Task<ActionResult<UserDto>> Patch(Guid id, [FromBody] UpdateUserDto dto)
        {
            try
            {
                if (dto == null) return BadRequest(new { Message = "Request body is required" });

                var existing = await _repo.GetByIdAsync(id);
                if (existing == null) return NotFound(new { Message = "User not found", UserId = id });

                // Validate DataAnnotations for provided fields
                if (!TryValidateModel(dto)) return ValidationProblem(ModelState);

                if (dto.FirstName is not null)
                {
                    if (string.IsNullOrWhiteSpace(dto.FirstName))
                    {
                        ModelState.AddModelError(nameof(dto.FirstName), "FirstName cannot be empty or whitespace when provided");
                        return ValidationProblem(ModelState);
                    }
                    existing.FirstName = dto.FirstName.Trim();
                }

                if (dto.LastName is not null)
                {
                    if (string.IsNullOrWhiteSpace(dto.LastName))
                    {
                        ModelState.AddModelError(nameof(dto.LastName), "LastName cannot be empty or whitespace when provided");
                        return ValidationProblem(ModelState);
                    }
                    existing.LastName = dto.LastName.Trim();
                }

                if (dto.Email is not null)
                {
                    if (string.IsNullOrWhiteSpace(dto.Email))
                    {
                        ModelState.AddModelError(nameof(dto.Email), "Email cannot be empty or whitespace when provided");
                        return ValidationProblem(ModelState);
                    }

                    var emailTrim = dto.Email.Trim();
                    // if changing email, ensure no duplicate
                    if (!string.Equals(existing.Email, emailTrim, StringComparison.OrdinalIgnoreCase))
                    {
                        var other = await _repo.FindByEmailAsync(emailTrim);
                        if (other is not null && other.Id != existing.Id)
                        {
                            return Conflict(new { Message = "Email already in use", Email = emailTrim });
                        }
                    }

                    existing.Email = emailTrim;
                }

                var updated = await _repo.UpdateAsync(existing);
                if (!updated) return StatusCode(500, "Could not update user.");

                InvalidateUserCache();

                return Ok(MapToDto(existing));
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while updating user {UserId}", id);
                return Problem(detail: "An unexpected error occurred while updating the user.", statusCode: 500);
            }
        }

        // DELETE: /api/delete/{id}
        [HttpDelete("delete/{id:guid}", Name = "DeleteUser")]
        public async Task<IActionResult> Delete(Guid id)
        {
            try
            {
                var removed = await _repo.RemoveAsync(id);
                if (!removed) return NotFound(new { Message = "User not found", UserId = id });
                InvalidateUserCache();
                return NoContent();
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "An error occurred while deleting user {UserId}", id);
                return Problem(detail: "An unexpected error occurred while deleting the user.", statusCode: 500);
            }
        }

        private static UserDto MapToDto(User u) => new UserDto
        {
            Id = u.Id,
            FirstName = u.FirstName,
            LastName = u.LastName,
            Email = u.Email,
            CreatedAt = u.CreatedAt
        };

        private static string ComputeHash(string input)
        {
            using var sha = System.Security.Cryptography.SHA256.Create();
            var bytes = System.Text.Encoding.UTF8.GetBytes(input);
            var hash = sha.ComputeHash(bytes);
            return Convert.ToBase64String(hash);
        }

        private void InvalidateUserCache()
        {
            // Basic approach: clear entire cache by iterating known keys pattern is not available in IMemoryCache,
            // so we opt to remove a small set of likely keys (first page variants). For production use a better cache strategy.
            for (int size = 10; size <= 100; size *= 10)
            {
                var key = $"users:page=1:size={size}";
                _cache.Remove(key);
                _cache.Remove(key + ":total");
            }
            // Also remove default page
            _cache.Remove("users:page=1:size=50");
            _cache.Remove("users:page=1:size=50:total");
        }
    }
}
