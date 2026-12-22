namespace VCC.Web.Modules.Content
{
    public sealed class CatalogSyncBus
    {
        public event Action? CatalogChanged;

        public void NotifyCatalogChanged()
        {
            CatalogChanged?.Invoke();
        }
    }
}