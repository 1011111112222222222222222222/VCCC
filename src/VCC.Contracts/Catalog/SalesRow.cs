using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace VCC.Contracts.Catalog
{
   
        public class SalesRow
        {
            public string ProductId { get; set; } = "";
            public string Category { get; set; } = "";
            public string ProductName { get; set; } = "";
            public decimal Price { get; set; }
            public decimal UnitCost { get; set; }
            public int? Stock { get; set; }
            public int[] Quantity { get; set; } = new int[4];
            public decimal[] Revenue { get; set; } = new decimal[4];
            public decimal[] Expense { get; set; } = new decimal[4];
        }

        public record CostRequest(string ProductId, int Year, int Quarter, decimal UnitCost, decimal Expense);
    }
