namespace System.Drawing.Printing;

public static class PrintDocumentExtension
{
    /// <summary>
    /// Prints this instance.
    /// </summary>
    public static void Print(this PrintDocument document)
    {
        var printDialog = new System.Windows.Forms.PrintDialog // Gtk4: disambiguate from Gtk.PrintDialog
        {
            Document = document,
            // PrinterSettings.PrintToFile prints to a PDF file named PrinterSettings.PrintFileName, as WinForms prints to a file.
            AllowPrintToFile = document.PrinterSettings.PrintToFile,
            PrintToFile = document.PrinterSettings.PrintToFile
        };
        printDialog.Document.DocumentName = document.DocumentName;
        // Print() used to show the print dialog. In WinForms it prints straight to the configured
        // printer; showing a dialog is the caller's choice via PrintDialog.
        printDialog.RunPrint(null, false);
    }

}
