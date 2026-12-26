using System.ComponentModel.DataAnnotations;

namespace AmzonClone.Web.Models.Admin
{
    public class RestockProductRequest
    {
        [Range(1, 100000)]
        public int Quantity { get; set; }
    }
}
