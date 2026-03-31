using System.Collections.Concurrent;

var builder = WebApplication.CreateBuilder(args);

// Добавляем CORS для разработки
builder.Services.AddCors(options =>
{
    options.AddPolicy("AllowAll", policy =>
    {
        policy.AllowAnyOrigin()
              .AllowAnyMethod()
              .AllowAnyHeader();
    });
});

var app = builder.Build();

// Включаем CORS
app.UseCors("AllowAll");

// Раздача статических файлов
app.UseDefaultFiles();
app.UseStaticFiles();

// ---------- API Endpoints ----------
app.MapPost("/api/santa/register", (RegisterRequest req) =>
{
    try
    {
        var response = SantaService.Register(req.Name);
        return Results.Ok(response);
    }
    catch (ArgumentException ex)
    {
        return Results.BadRequest(new { error = ex.Message });
    }
});

app.MapPost("/api/santa/wish", (WishRequest req) =>
{
    try
    {
        SantaService.SaveWish(req.Name, req.Wish);
        return Results.Ok(new WishResponse("wish saved"));
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
});

app.MapGet("/api/santa/wish/{name}", (string name) =>
{
    try
    {
        var result = SantaService.GetWish(name);
        return Results.Ok(result);
    }
    catch (KeyNotFoundException ex)
    {
        return Results.NotFound(new { error = ex.Message });
    }
});

app.Run();

// ---------- Модели ----------
public record RegisterRequest(string Name);
public record RegisterResponse(string UserName, string GiftFor);
public record WishRequest(string Name, string Wish);
public record WishResponse(string Status);
public record WishResult(string Name, string Wish);

// ---------- Хранилище в памяти ----------
public static class SantaService
{
    private static readonly List<string> _participants = new();
    private static readonly Dictionary<string, string> _assignments = new();
    private static readonly Dictionary<string, string> _wishes = new();
    private static readonly object _lock = new();

    public static RegisterResponse Register(string name)
    {
        lock (_lock)
        {
            name = name.Trim();
            if (string.IsNullOrWhiteSpace(name))
                throw new ArgumentException("Имя не может быть пустым.");

            bool isNew = !_participants.Contains(name);
            if (isNew)
            {
                _participants.Add(name);
                _wishes[name] = "";
            }

            if (_participants.Count >= 2)
                ReassignAll();

            string giftFor = _assignments.GetValueOrDefault(name, "");
            return new RegisterResponse(name, giftFor);
        }
    }

    private static void ReassignAll()
    {
        if (_participants.Count < 2)
        {
            foreach (var p in _participants)
                _assignments[p] = "";
            return;
        }

        var shuffled = _participants.OrderBy(_ => Guid.NewGuid()).ToList();
        var newAssignments = new Dictionary<string, string>();
        for (int i = 0; i < shuffled.Count; i++)
        {
            var giver = shuffled[i];
            var receiver = shuffled[(i + 1) % shuffled.Count];
            newAssignments[giver] = receiver;
        }
        
        _assignments.Clear();
        foreach (var kvp in newAssignments)
            _assignments[kvp.Key] = kvp.Value;
    }

    public static void SaveWish(string name, string wish)
    {
        lock (_lock)
        {
            name = name.Trim();
            if (!_participants.Contains(name))
                throw new KeyNotFoundException("Пользователь не зарегистрирован.");
            _wishes[name] = wish?.Trim() ?? "";
        }
    }

    public static WishResult GetWish(string name)
    {
        lock (_lock)
        {
            name = name.Trim();
            if (!_participants.Contains(name))
                throw new KeyNotFoundException("Пользователь не найден.");
            return new WishResult(name, _wishes.GetValueOrDefault(name, ""));
        }
    }
}