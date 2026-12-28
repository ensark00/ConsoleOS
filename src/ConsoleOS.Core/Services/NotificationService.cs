using ConsoleOS.Core.Models;

namespace ConsoleOS.Core.Services;

public sealed class NotificationService
{
    private readonly List<NotificationItem> _items = new();
    private readonly object _sync = new();

    public event EventHandler<NotificationItem>? NotificationAdded;
    public event EventHandler? NotificationsChanged;

    public bool DoNotDisturb { get; set; }

    public IReadOnlyList<NotificationItem> GetAll()
    {
        lock (_sync)
            return _items.ToList();
    }

    public int UnreadCount
    {
        get
        {
            lock (_sync)
                return _items.Count(n => !n.IsRead);
        }
    }

    public NotificationItem Push(string title, string message, NotificationKind kind = NotificationKind.Info, string source = "ConsoleOS")
    {
        var item = new NotificationItem
        {
            Title = title,
            Message = message,
            Kind = kind,
            Source = source,
            TimestampUtc = DateTime.UtcNow
        };

        lock (_sync)
        {
            _items.Insert(0, item);
            if (_items.Count > 100)
                _items.RemoveRange(100, _items.Count - 100);
        }

        if (!DoNotDisturb || kind == NotificationKind.Controller || kind == NotificationKind.Error)
            NotificationAdded?.Invoke(this, item);

        NotificationsChanged?.Invoke(this, EventArgs.Empty);
        return item;
    }

    public void MarkAllRead()
    {
        lock (_sync)
        {
            foreach (var item in _items)
                item.IsRead = true;
        }
        NotificationsChanged?.Invoke(this, EventArgs.Empty);
    }

    public void Clear()
    {
        lock (_sync)
            _items.Clear();
        NotificationsChanged?.Invoke(this, EventArgs.Empty);
    }
}
