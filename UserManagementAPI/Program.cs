using System.Text;
using System.IdentityModel.Tokens.Jwt;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using UserManagementAPI.Repositories;
using UserManagementAPI.Middleware;
using Microsoft.OpenApi.Models;
using UserManagementAPI.Services;

var builder = WebApplication.CreateBuilder(args);

// Add services to the container.
builder.Services.AddControllers();

// Memory cache for simple caching
builder.Services.AddMemoryCache();

// Register token store (in-memory) - cleared when app restarts
builder.Services.AddSingleton<ITokenStore, InMemoryTokenStore>();

// JWT configuration (simple demo secret - replace in production)
var jwtKey = builder.Configuration["Jwt:Key"] ?? "change_this_secret_for_production";
var keyBytes = Encoding.UTF8.GetBytes(jwtKey);
builder.Services.AddAuthentication(options =>
{
    options.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
    options.DefaultChallengeScheme = JwtBearerDefaults.AuthenticationScheme;
}).AddJwtBearer(options =>
{
    options.RequireHttpsMetadata = false;
    options.SaveToken = true;
    options.TokenValidationParameters = new TokenValidationParameters
    {
        ValidateIssuer = false,
        ValidateAudience = false,
        ValidateLifetime = true,
        ValidateIssuerSigningKey = true,
        IssuerSigningKey = new SymmetricSecurityKey(keyBytes)
    };

    // Validate token jti against token store
    options.Events = new JwtBearerEvents
    {
        OnTokenValidated = async ctx =>
        {
            var tokenStore = ctx.HttpContext.RequestServices.GetService(typeof(ITokenStore)) as ITokenStore;
            var jti = ctx.SecurityToken is JwtSecurityToken jwt ? jwt.Id : null;
            if (jti is null) { ctx.Fail("Missing jti"); return; }
            var valid = await tokenStore.IsValidAsync(jti);
            if (!valid) ctx.Fail("Token revoked or invalid");
        }
    };
});

// Swagger / OpenAPI via Swashbuckle
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen(c =>
{
    c.SwaggerDoc("v1", new OpenApiInfo { Title = "UserManagementAPI", Version = "v1" });
    // Add JWT bearer support in Swagger
    c.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Description = "JWT Authorization header using the Bearer scheme. Example: \"Bearer {token}\"",
        Name = "Authorization",
        In = ParameterLocation.Header,
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT"
    });

    c.AddSecurityRequirement(new OpenApiSecurityRequirement
    {
        {
            new OpenApiSecurityScheme
            {
                Reference = new OpenApiReference { Type = ReferenceType.SecurityScheme, Id = "Bearer" }
            },
            Array.Empty<string>()
        }
    });
});

// Register in-memory user repository
builder.Services.AddSingleton<IUserRepository, InMemoryUserRepository>();

var app = builder.Build();

// Clear tokens on startup (in-memory store cleared automatically but call explicitly)
var tokenStore = app.Services.GetService(typeof(ITokenStore)) as ITokenStore;
if (tokenStore is not null) await tokenStore.ClearAllAsync();

// Configure the HTTP request pipeline.
if (app.Environment.IsDevelopment())
{
    app.UseDeveloperExceptionPage();
}

// Global error handling middleware should be first to catch unhandled exceptions
app.UseMiddleware<ErrorHandlingMiddleware>();

// Enable Swagger UI
app.UseSwagger();
app.UseSwaggerUI(c =>
{
    c.SwaggerEndpoint("/swagger/v1/swagger.json", "UserManagementAPI v1");
    c.RoutePrefix = "swagger"; // serve at '/swagger'
});

// Redirect root requests to /swagger so Swagger becomes the default page
app.Use(async (context, next) =>
{
    var path = context.Request.Path.Value ?? string.Empty;
    if (path == "/" || path.Equals("/index.html", StringComparison.OrdinalIgnoreCase))
    {
        context.Response.Redirect("/swagger");
        return;
    }

    await next();
});

app.UseHttpsRedirection();

// Authentication/Authorization
app.UseAuthentication();

app.UseAuthorization();

// Request logging middleware logs each request/response to daily files
app.UseMiddleware<RequestLoggingMiddleware>();

app.MapControllers();

app.Run();
