using System.Text;
using Backend.Application.Submissions;
using Backend.Application.Topics;
using Xunit;

namespace Backend.Tests;

// B10/R13: nội dung PDF được kiểm bằng cấu trúc (đầu, startxref hợp lệ, %%EOF), không chỉ chữ ký đầu hoặc phần mở rộng;
// đề cương và báo cáo dùng cùng một hàm kiểm tra và cùng ngưỡng 20 MB.
public sealed class PdfValidationTests
{
    private static byte[] Ascii(string text) => Encoding.ASCII.GetBytes(text);

    [Theory]
    [InlineData("%PDF-1.7\n1 0 obj\n<< >>\nendobj\nxref\n0 1\ntrailer\n<< >>\nstartxref\n20\n%%EOF\n")]
    [InlineData("%PDF-2.0\nthan\r\nstartxref\r\n0\r\n%%EOF\r\n")]
    // Rác sau %%EOF trong cửa sổ cuối vẫn là PDF theo đặc tả.
    [InlineData("%PDF-1.4\nthan tep\nstartxref\n5\n%%EOF\nrac rac rac")]
    public void StructurallyValidPdfIsAccepted(string text) => Assert.True(SubmissionPolicy.IsPdf(Ascii(text)));

    [Theory]
    [InlineData("")]
    [InlineData("%PDF-1.7")]
    // Chỉ ghép chữ ký đầu với dấu kết.
    [InlineData("%PDF-1.7\nnoi dung gia\n%%EOF")]
    // Bị cắt cụt: mất %%EOF hoặc mất độ lệch.
    [InlineData("%PDF-1.7\nthan tep dai\nstartxref\n20\n")]
    [InlineData("%PDF-1.7\nthan tep dai\nstartxref\n%%EOF")]
    // Độ lệch ngoài tệp hoặc không phải số.
    [InlineData("%PDF-1.7\nthan tep\nstartxref\n999999\n%%EOF")]
    [InlineData("%PDF-1.7\nthan tep\nstartxref\nabc\n%%EOF")]
    [InlineData("%PDF-1.7\nthan tep\nstartxref\n-5\n%%EOF")]
    // Không có chữ ký đầu (tệp docx/zip/ảnh đổi đuôi .pdf).
    [InlineData("PK\u0003\u0004 noi dung docx\nstartxref\n0\n%%EOF")]
    public void FakeOrTruncatedPdfIsRejected(string text) => Assert.False(SubmissionPolicy.IsPdf(Ascii(text)));

    [Fact]
    public void TrailerOutsideTheLastKilobyteIsRejected()
    {
        var bytes = Ascii("%PDF-1.7\nthan\nstartxref\n0\n%%EOF\n" + new string('x', 2000));
        Assert.False(SubmissionPolicy.IsPdf(bytes));
    }

    [Fact]
    public void OutlineAndReportUseTheSameRuleAndTheSameLimit()
    {
        var valid = Ascii("%PDF-1.7\nthan\nstartxref\n0\n%%EOF\n");
        var fake = Ascii("%PDF-1.7\nchi co dau va ket\n%%EOF");
        Assert.True(OutlineRules.IsPdf(valid));
        Assert.False(OutlineRules.IsPdf(fake));
        Assert.Equal(SubmissionPolicy.MaxBytes, OutlineRules.MaxFileBytes);
        Assert.Null(OutlineRules.FileError(valid));
        Assert.Equal(OutlineRules.NotPdfMessage, OutlineRules.FileError(fake));
        Assert.Equal(OutlineRules.EmptyFileMessage, OutlineRules.FileError([]));
        // Vượt đúng một byte thì bị từ chối trước khi xét nội dung.
        Assert.Equal(OutlineRules.TooLargeMessage, OutlineRules.FileError(new byte[OutlineRules.MaxFileBytes + 1]));
    }
}
