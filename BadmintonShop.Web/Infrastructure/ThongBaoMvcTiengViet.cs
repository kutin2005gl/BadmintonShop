using Microsoft.AspNetCore.Mvc.ModelBinding.Metadata;

namespace BadmintonShop.Web.Infrastructure;

/// <summary>Thay thong bao loi gan ket du lieu (model binding) mac dinh tieng Anh bang tieng Viet (LOG-11).</summary>
public static class ThongBaoMvcTiengViet
{
    // TV1: gan thong bao tieng Viet cho cac loi model binding mac dinh ("The value '' is invalid", "The field X must be a number"...)
    public static void Ap(DefaultModelBindingMessageProvider p)
    {
        p.SetValueMustNotBeNullAccessor(_ => "Vui lòng nhập giá trị.");
        p.SetMissingBindRequiredValueAccessor(n => $"Thiếu giá trị cho '{n}'.");
        p.SetMissingKeyOrValueAccessor(() => "Vui lòng nhập giá trị.");
        p.SetMissingRequestBodyRequiredValueAccessor(() => "Nội dung yêu cầu bị trống.");
        p.SetAttemptedValueIsInvalidAccessor((v, n) => $"Giá trị '{v}' không hợp lệ cho {n}.");
        p.SetNonPropertyAttemptedValueIsInvalidAccessor(v => $"Giá trị '{v}' không hợp lệ.");
        p.SetUnknownValueIsInvalidAccessor(n => $"Giá trị không hợp lệ cho {n}.");
        p.SetNonPropertyUnknownValueIsInvalidAccessor(() => "Giá trị không hợp lệ.");
        p.SetValueIsInvalidAccessor(v => $"Giá trị '{v}' không hợp lệ.");
        p.SetValueMustBeANumberAccessor(n => $"{n} phải là một số.");
        p.SetNonPropertyValueMustBeANumberAccessor(() => "Giá trị phải là một số.");
    }
}
