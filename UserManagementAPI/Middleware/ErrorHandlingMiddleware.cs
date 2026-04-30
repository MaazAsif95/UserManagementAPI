using System;
using System.Collections.Generic;
using System.Text.Json;
using System.Threading.Tasks;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.Mvc;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;

namespace UserManagementAPI.Middleware
{
    public class ErrorHandlingMiddleware
    {
        private readonly RequestDelegate _next;
        private readonly IWebHostEnvironment _env;
        private readonly ILogger<ErrorHandlingMiddleware> _logger;

        public ErrorHandlingMiddleware(RequestDelegate next, IWebHostEnvironment env, ILogger<ErrorHandlingMiddleware> logger)
        {
            _next = next;
            _env = env;
            _logger = logger;
        }

        public async Task InvokeAsync(HttpContext context)
        {
            try
            {
                await _next(context);
            }
            catch (Exception ex)
            {
                _logger.LogError(ex, "Unhandled exception processing request {Method} {Path}", context.Request?.Method, context.Request?.Path);

                var status = MapStatusCode(ex);
                var title = MapTitle(ex);

                var problem = new ProblemDetails
                {
                    Status = status,
                    Title = title,
                    Detail = _env.IsDevelopment() ? ex.ToString() : "An unexpected error occurred.",
                    Instance = context.Request?.Path
                };

                context.Response.Clear();
                context.Response.StatusCode = status;
                context.Response.ContentType = "application/problem+json";

                var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
                var json = JsonSerializer.Serialize(problem, options);
                await context.Response.WriteAsync(json);
            }
        }

        private static int MapStatusCode(Exception ex) => ex switch
        {
            ArgumentNullException => StatusCodes.Status400BadRequest,
            ArgumentException => StatusCodes.Status400BadRequest,
            KeyNotFoundException => StatusCodes.Status404NotFound,
            UnauthorizedAccessException => StatusCodes.Status401Unauthorized,
            _ => StatusCodes.Status500InternalServerError
        };

        private static string MapTitle(Exception ex) => ex switch
        {
            ArgumentNullException ane => ane.Message,
            ArgumentException ae => ae.Message,
            KeyNotFoundException knf => knf.Message,
            UnauthorizedAccessException ua => ua.Message ?? "Unauthorized",
            _ => "An unexpected error occurred"
        };
    }
}
