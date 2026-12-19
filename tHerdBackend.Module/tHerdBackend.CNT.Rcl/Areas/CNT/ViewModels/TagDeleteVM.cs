using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace tHerdBackend.CNT.Rcl.Areas.CNT.ViewModels
{
	public class TagDeleteVM
	{
		public int TagId { get; set; }
		public string TagName { get; set; }
		public bool IsActive { get; set; }
		public List<string> BoundPages { get; set; } = new();

		/// <summary>綁在這個標籤上的商品數（CNT_ProductTag）。標籤一刪，這些綁定會被連動刪除。</summary>
		public int BoundProductCount { get; set; }
	}

}
