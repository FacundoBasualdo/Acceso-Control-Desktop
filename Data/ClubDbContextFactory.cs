using Microsoft.EntityFrameworkCore.Design;

namespace ClubControlAcceso.Data
{
    public class ClubDbContextFactory : IDesignTimeDbContextFactory<ClubDbContext>
    {
        public ClubDbContext CreateDbContext(string[] args)
        {
            return new ClubDbContext();
        }
    }
}