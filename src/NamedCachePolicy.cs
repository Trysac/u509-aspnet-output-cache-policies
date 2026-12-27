using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Http;
using Microsoft.AspNetCore.OutputCaching;
using Microsoft.Extensions.Primitives;

namespace Trysac.AspnetOutputCachePolicies;

internal sealed class NamedCachePolicy : IOutputCachePolicy
{
    private const string UserRuleKey = "user";
    private const string AnonymousUser = "anonymous";
    private static readonly StringValues AllQueryKeys = new("*");

    private readonly TagTemplate[] _tags;
    private readonly string[] _queryKeys;
    private readonly string[] _headerNames;
    private readonly string[] _routeValueNames;
    private readonly bool _varyByUser;
    private readonly TimeSpan? _expiry;

    internal NamedCachePolicy(
        TagTemplate[] tags,
        string[] queryKeys,
        string[] headerNames,
        string[] routeValueNames,
        bool varyByUser,
        TimeSpan? expiry)
    {
        _tags = tags;
        _queryKeys = queryKeys;
        _headerNames = headerNames;
        _routeValueNames = routeValueNames;
        _varyByUser = varyByUser;
        _expiry = expiry;
    }

    public ValueTask CacheRequestAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        var http = context.HttpContext;
        var allowed = HttpMethods.IsGet(http.Request.Method) || HttpMethods.IsHead(http.Request.Method);
        var hasAuthorization = !StringValues.IsNullOrEmpty(http.Request.Headers.Authorization);
        var authenticated = http.User.Identity?.IsAuthenticated == true;
        var userValue = AnonymousUser;

        if (allowed)
        {
            if (_varyByUser)
            {
                var identified = IdentifyUser(http.User);
                if (identified is not null)
                {
                    userValue = identified;
                }
                else
                {
                    allowed = !authenticated && !hasAuthorization;
                }
            }
            else
            {
                allowed = !authenticated && !hasAuthorization;
            }
        }

        context.EnableOutputCaching = true;
        context.AllowCacheLookup = allowed;
        context.AllowCacheStorage = allowed;
        context.AllowLocking = true;
        if (!allowed)
        {
            return ValueTask.CompletedTask;
        }

        foreach (var template in _tags)
        {
            var tag = template.Resolve(http.Request.RouteValues);
            if (!TagTemplate.IsValidTag(tag))
            {
                context.AllowCacheLookup = false;
                context.AllowCacheStorage = false;
                return ValueTask.CompletedTask;
            }

            context.Tags.Add(tag);
        }

        var rules = context.CacheVaryByRules;
        rules.QueryKeys = _queryKeys.Length == 0 ? AllQueryKeys : new StringValues(_queryKeys);
        if (_headerNames.Length > 0)
        {
            rules.HeaderNames = new StringValues(_headerNames);
        }

        if (_routeValueNames.Length > 0)
        {
            rules.RouteValueNames = new StringValues(_routeValueNames);
        }

        if (_varyByUser)
        {
            rules.VaryByValues[UserRuleKey] = userValue;
        }

        if (_expiry is { } expiry)
        {
            context.ResponseExpirationTimeSpan = expiry;
        }

        return ValueTask.CompletedTask;
    }

    public ValueTask ServeFromCacheAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        return ValueTask.CompletedTask;
    }

    public ValueTask ServeResponseAsync(OutputCacheContext context, CancellationToken cancellation)
    {
        ArgumentNullException.ThrowIfNull(context);
        var response = context.HttpContext.Response;
        if (!StringValues.IsNullOrEmpty(response.Headers.SetCookie) || response.StatusCode != StatusCodes.Status200OK)
        {
            context.AllowCacheStorage = false;
        }

        return ValueTask.CompletedTask;
    }

    private static string? IdentifyUser(ClaimsPrincipal user)
    {
        var identity = user.Identity;
        if (identity is null || !identity.IsAuthenticated)
        {
            return null;
        }

        var id = user.FindFirst(ClaimTypes.NameIdentifier)?.Value
            ?? user.FindFirst("sub")?.Value
            ?? identity.Name;
        if (string.IsNullOrEmpty(id))
        {
            return null;
        }

        return Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(id)));
    }
}
