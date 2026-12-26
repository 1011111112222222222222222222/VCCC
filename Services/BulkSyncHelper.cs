using Microsoft.EntityFrameworkCore;

namespace VCCC.Services
{
    public static class BulkSyncHelper
    {
        public static async Task SaveInBatchesAsync<T>(
            DbContext db,
            IEnumerable<T> newItems,
            IEnumerable<T> updatedItems,
            int batchSize = 2000) where T : class
        {
            var prevDetect = db.ChangeTracker.AutoDetectChangesEnabled;
            db.ChangeTracker.AutoDetectChangesEnabled = false;

            try
            {
                foreach (var batch in newItems.Chunk(batchSize))
                {
                    await db.Set<T>().AddRangeAsync(batch);
                    await db.SaveChangesAsync();
                    db.ChangeTracker.Clear();
                }

                foreach (var batch in updatedItems.Chunk(batchSize))
                {
                    db.Set<T>().UpdateRange(batch);
                    await db.SaveChangesAsync();
                    db.ChangeTracker.Clear();
                }
            }
            finally
            {
                db.ChangeTracker.AutoDetectChangesEnabled = prevDetect;
            }
        }
    }
}
