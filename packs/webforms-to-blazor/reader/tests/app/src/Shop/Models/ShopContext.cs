using System.Data.Entity;
using System.Data.Entity.ModelConfiguration;

namespace Shop.Models
{
    public class ShopContext : DbContext
    {
        public ShopContext() : base("name=ShopContext")
        {
        }

        public DbSet<Order> Orders { get; set; }

        public DbSet<Status> Statuses { get; set; }

        protected override void OnModelCreating(DbModelBuilder builder)
        {
            ConfigureOrder(builder.Entity<Order>());
            builder.Entity<Status>().Property(s => s.Name).IsRequired().HasMaxLength(20);
        }

        void ConfigureOrder(EntityTypeConfiguration<Order> builder)
        {
            builder.ToTable("OrderHeader");
            builder.HasKey(o => o.Id);
            builder.Property(o => o.Id).HasDatabaseGeneratedOption(DatabaseGeneratedOption.None);
            builder.Property(o => o.Customer).IsRequired();
            builder.Ignore(o => o.Note);
            builder.HasOptional(o => o.Status).WithMany().HasForeignKey(o => o.StatusId);
        }
    }
}
