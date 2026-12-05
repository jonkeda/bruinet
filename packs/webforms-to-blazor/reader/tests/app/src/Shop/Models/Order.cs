using System.ComponentModel.DataAnnotations;

namespace Shop.Models
{
    public class Order
    {
        public Order()
        {
            Picture = DefaultPicture;
        }

        public const string DefaultPicture = "none.png";

        public int Id { get; set; }

        [StringLength(80)]
        public string Customer { get; set; }

        public string Picture { get; set; }

        [Range(0, 1000)]
        public decimal Total { get; set; }

        public int? StatusId { get; set; }

        public Status Status { get; set; }

        public string Note { get; set; }
    }

    public class Status
    {
        public int Id { get; set; }

        public string Name { get; set; }
    }
}
