using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace AmazonClone.Application.Features.Products.DTOs
{
    public class RestockProductDto
    {
        [Range(1, 100000)]
        public int Quantity { get; set; }
    }
}
