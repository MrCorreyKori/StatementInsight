using BankReadingSystem.Web.ViewModels;
using CsvHelper;
using System.Globalization;
using System.Text;

namespace BankReadingSystem.Web.Services;

public interface ICsvExportService
{
    byte[] ExportReportRows(IEnumerable<ReportRowViewModel> rows);

    byte[] ExportVendorSummaries(IEnumerable<VendorReportSummaryViewModel> rows);
}

public class CsvExportService : ICsvExportService
{
    public byte[] ExportReportRows(IEnumerable<ReportRowViewModel> rows)
    {
        using var stream = new MemoryStream();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

        csv.WriteRecords(rows);
        writer.Flush();
        return stream.ToArray();
    }

    public byte[] ExportVendorSummaries(IEnumerable<VendorReportSummaryViewModel> rows)
    {
        using var stream = new MemoryStream();
        using var writer = new StreamWriter(stream, new UTF8Encoding(encoderShouldEmitUTF8Identifier: true), leaveOpen: true);
        using var csv = new CsvWriter(writer, CultureInfo.InvariantCulture);

        csv.WriteRecords(rows);
        writer.Flush();
        return stream.ToArray();
    }
}
