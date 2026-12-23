using Microsoft.EntityFrameworkCore;
using tHerdBackend.Core.DTOs.PROD;
using tHerdBackend.Infra.Models;

namespace tHerdBackend.Infra.Repository.PROD.Assemblers
{
    /// <summary>
    /// 商品規格組裝
    /// </summary>
    public static class ProductSpecAssembler
    {
        public static async Task<List<ProdSpecificationConfigDto>> BuildSpecConfigsAsync(
            tHerdDBContext db, List<ProdProductSkuDto> skus)
        {
            var specOptionIds = skus
                .SelectMany(s => s.SpecValues.Select(v => v.SpecificationOptionId))
                .Distinct()
                .ToList();

            if (!specOptionIds.Any()) return new();

            var options = await db.ProdSpecificationOptions.AsNoTracking()
                .Where(o => specOptionIds.Contains(o.SpecificationOptionId))
                .OrderBy(o => o.OrderSeq).ThenBy(o => o.SpecificationOptionId)
                .ToListAsync();

            var configs = await db.ProdSpecificationConfigs.AsNoTracking()
                .Where(c => options.Select(o => o.SpecificationConfigId).Distinct().Contains(c.SpecificationConfigId))
                .OrderBy(c => c.OrderSeq).ThenBy(c => c.SpecificationConfigId)
                .ToListAsync();

            // 規格選項 → 第一個使用它的 SKU
            var skuByOption = skus
                .SelectMany(s => s.SpecValues.Select(v => new { v.SpecificationOptionId, s.SkuId }))
                .GroupBy(x => x.SpecificationOptionId)
                .ToDictionary(g => g.Key, g => g.First().SkuId);
            var optionsByConfig = options.ToLookup(o => o.SpecificationConfigId);

            return configs.Select(c => new ProdSpecificationConfigDto
            {
                SpecificationConfigId = c.SpecificationConfigId,
                GroupName = c.GroupName,
                OrderSeq = c.OrderSeq,
                SpecOptions = optionsByConfig[c.SpecificationConfigId]
                    .Select(o => new ProdSpecificationOptionDto
                    {
                        SpecificationOptionId = o.SpecificationOptionId,
                        SpecificationConfigId = o.SpecificationConfigId,
                        OptionName = o.OptionName,
                        OrderSeq = o.OrderSeq,
                        SkuId = skuByOption.GetValueOrDefault(o.SpecificationOptionId)
                    }).ToList()
            }).ToList();
        }
    }
}
