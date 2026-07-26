using System.ComponentModel.DataAnnotations;

namespace KPILib.Models
{
    public class SalesDetails
    {
        [Key]
        public int SalesDetailsID { get; set; }
        public int SalesID { get; set; }
        public int ProductID { get; set; }
        public string ProductName { get; set; }
        [Required(ErrorMessage = "Required")]
        [Display(Name = "Qty")]
        public int Qty { get; set; }
        [Display(Name = "Spl Instruction")]
        public string Instructions { get; set; }
        [Required(ErrorMessage = "Required")]
        [Display(Name = "Colour")]
        public string Color { get; set; }
        [Required(ErrorMessage = "Required")]
        public string Gms { get; set; }
        public string GMSName { get; set; }
        public string Package { get; set; }
        public string Rate { get; set; }
        public bool SampleReq { get; set; }
        public int QtyProduced { get; set; }
        public int QtyToDispatch { get; set; }
        public int QtyDispatched { get; set; }
        public int QtyBal { get; set; }
        public int ReadyQty { get; set; }
        public int QtyBlocked { get; set; }
        public int QtyRMBlocked { get; set; }
        public int QtyInProduction { get; set; }
        [Display(Name = "Status")]
        public int SalesStatusID { get; set; }
        public string SalesStatusName { get; set; }
        public bool ShowAction { get; set; } = true;
    }
}
