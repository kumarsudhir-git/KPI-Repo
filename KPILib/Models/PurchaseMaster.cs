using System;
using System.Collections.Generic;
using System.Text;
using System.ComponentModel.DataAnnotations;

namespace KPILib.Models
{
    public class PurchaseMaster
    {
        [Key]
        //[Display(Name = "PO Number")]
        public int PurchaseID { get; set; }

        [DisplayFormat(DataFormatString = "{0:dd-MMM-yyyy}", ApplyFormatInEditMode = true)]
        [Display(Name = "PO Date")]
        public System.DateTime PurchaseDate { get; set; }

        [Required(ErrorMessage = "Required")]
        [Display(Name = "Vendor / Location")]
        public int CompanyLocationID { get; set; }

        [Required(ErrorMessage = "Select a company")]
        [Display(Name = "Company")]
        public int? CompanyID { get; set; }

        [Required(ErrorMessage = "Select a company location")]
        [Display(Name = "Company Location")]
        public int? CompanyLocationMasterID { get; set; }

        [Display(Name = "Vendor / Location")]
        public string CompanyLocation { get; set; }
        [Required(ErrorMessage = "Required")]
        public string Instructions { get; set; }

        [Display(Name = "Status")]
        [Editable(allowEdit: false)]
        public int PurchaseStatusID { get; set; }

        [Editable(allowEdit: false)]
        public string Status { get; set; }

        public int UserID { get; set; }

        [Display(Name = "User")]
        [Editable(allowEdit: false)]
        public string User { get; set; }
        [Required(ErrorMessage = "Required")]
        [Display(Name = "PO Number")]
        public string PONumber { get; set; }
        public string GST { get; set; }
        public string GSTName { get; set; }
        public decimal? Rate { get; set; }
        [Display(Name = "Quantity")]
        public decimal? Qty { get; set; }
        public decimal? Discount { get; set; }
        public decimal? Amount { get; set; }
        public decimal? FinalAmount { get; set; }
        public string FinalAmountInWords { get; set; }

        [Display(Name = "Client Reference No")]
        public string ClientReferenceNo { get; set; }
        [Display(Name = "Terms of Delivery")]
        public string TermsOfDelivery { get; set; }

        [DisplayFormat(DataFormatString = "{0:dd-MMM-yyyy}", ApplyFormatInEditMode = true)]
        [Display(Name = "Delivery Due Date")]
        public DateTime? DelieveryDueDate { get; set; }

        [Display(Name = "Consignor")]
        public string Consignor { get; set; }

        [Display(Name = "Consignee")]
        public string Consignee { get; set; }

        public string ConsigneeAddress { get; set; }

        //public List<KeyValuePair> Locations { get; set; }

        public List<PurchaseDetails> LineItems { get; set; }
        public List<KeyValuePair> Materials { get; set; }

        public PurchaseMaster()
        {
            PurchaseStatusID = 10;
            //UserID = 1001;
            PurchaseDate = DateTime.Today;
            LineItems = new List<PurchaseDetails>();
            //Locations = new List<KeyValuePair>();
            Materials = new List<KeyValuePair>();
        }
    }

    public class PurchaseMasterResponse
    {
        public PurchaseMaster data { get; set; }
        public ResponseObj Response { get; set; }

        public PurchaseMasterResponse()
        {
            this.data = new PurchaseMaster();
            this.Response = new ResponseObj();
        }
    }

    public class PurchaseMastersResponse
    {
        public List<PurchaseMaster> data { get; set; }
        public ResponseObj Response { get; set; }

        public PurchaseMastersResponse()
        {
            this.data = new List<PurchaseMaster>();
            this.Response = new ResponseObj();
        }
    }

}
