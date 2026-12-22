public class CatalogState
{
    public event Action? Changed;
    public void NotifyChanged() => Changed?.Invoke();
}