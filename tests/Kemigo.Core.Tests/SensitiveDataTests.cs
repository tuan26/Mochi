using Kemigo.Core;
using Xunit;

namespace Kemigo.Core.Tests;

public class SensitiveDataTests
{
    [Theory]
    [InlineData("mật khẩu của tôi là abc123", "mật khẩu hoặc mã xác thực")]
    [InlineData("OTP: 482913", "mật khẩu hoặc mã xác thực")]
    [InlineData("thẻ 4111 1111 1111 1111 nhé", "số thẻ ngân hàng")]
    [InlineData("cccd 001099012345", "số căn cước")]
    [InlineData("gọi 0912 345 678", "số điện thoại")]
    [InlineData("gửi tới a.b@example.com", "địa chỉ email")]
    public void Finds(string text, string kind) => Assert.Equal([kind], SensitiveData.Find(text));

    [Theory]
    [InlineData("quên mật khẩu wifi thì làm sao")]
    [InlineData("tính 1500000 cộng 2300000")]
    [InlineData("doanh thu 1234567890123")]
    [InlineData("B2: 95000 | C2: 380000 | D2: 2026-11-01")]
    [InlineData("password là gì")]
    public void Ignores_ordinary_text(string text) => Assert.Empty(SensitiveData.Find(text));
}
