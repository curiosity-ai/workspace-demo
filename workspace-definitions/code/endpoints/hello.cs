[endpoint: Curiosity.Endpoints.Path("hello")]
[endpoint: Curiosity.Endpoints.AccessMode("AllUsers")]

// The simplest possible endpoint: the value you return is the HTTP response.
// See the curiosity-endpoints skill (.claude/skills/) for the full scope and patterns.
return $"Hello from the Medicine Explorer workspace — {DateTimeOffset.UtcNow:u}";
