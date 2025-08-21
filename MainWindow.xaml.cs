using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Text;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;

namespace ConversionTool1
{
    /// <summary>
    /// Interaction logic for MainWindow.xaml
    /// </summary>
    public partial class MainWindow : Window
    {
        private BackgroundWorker worker;
        public MainWindow()
        {
            InitializeComponent();
            InitializeBackgroundWorker();
        }


        private void InitializeBackgroundWorker()
        {
            worker = new BackgroundWorker();
            worker.WorkerReportsProgress = true;
            worker.DoWork += Worker_DoWork;
            worker.ProgressChanged += Worker_ProgressChanged;
            worker.RunWorkerCompleted += Worker_RunWorkerCompleted;
        }

        private void BrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.ValidateNames = false;
            dialog.CheckFileExists = false;
            dialog.CheckPathExists = true;
            dialog.FileName = "Folder Selection.";

            if (dialog.ShowDialog() == true)
            {
                string folderPath = Path.GetDirectoryName(dialog.FileName);
                TemplateFolderTextBox.Text = folderPath;
            }
        }

        private void OutputBrowseButton_Click(object sender, RoutedEventArgs e)
        {
            var dialog = new Microsoft.Win32.OpenFileDialog();
            dialog.ValidateNames = false;
            dialog.CheckFileExists = false;
            dialog.CheckPathExists = true;
            dialog.FileName = "Folder Selection.";

            if (dialog.ShowDialog() == true)
            {
                string folderPath = Path.GetDirectoryName(dialog.FileName);
                OutputFolderTextBox.Text = folderPath;
            }
        }

        private void GenerateButton_Click(object sender, RoutedEventArgs e)
        {
            if (string.IsNullOrWhiteSpace(TemplateFolderTextBox.Text) ||
                !Directory.Exists(TemplateFolderTextBox.Text))
            {
                MessageBox.Show("Please select a valid template folder.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (string.IsNullOrWhiteSpace(TableNameTextBox.Text))
            {
                MessageBox.Show("Please enter a table name.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            if (string.IsNullOrWhiteSpace(OutputFolderTextBox.Text))
            {
                MessageBox.Show("Please select an output folder.", "Error",
                    MessageBoxButton.OK, MessageBoxImage.Error);
                return;
            }

            // Create output directory if it doesn't exist
            if (!Directory.Exists(OutputFolderTextBox.Text))
            {
                Directory.CreateDirectory(OutputFolderTextBox.Text);
            }

            // Parse table details
            List<TableColumn> columns = ParseTableDetails(TableDetailsTextBox.Text);

            // Start the background worker
            worker.RunWorkerAsync(new GenerationParams
            {
                TemplateFolder = TemplateFolderTextBox.Text,
                OutputFolder = OutputFolderTextBox.Text,
                TableName = TableNameTextBox.Text,
                Columns = columns
            });
        }

        private List<TableColumn> ParseTableDetails(string details)
        {
            List<TableColumn> columns = new List<TableColumn>();
            string[] lines = details.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries);

            foreach (string line in lines)
            {
                string[] parts = line.Split(new[] { '\t', ' ' }, StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                {
                    columns.Add(new TableColumn
                    {
                        Name = parts[0],
                        ColumnType = parts[1]
                    });
                }
            }

            return columns;
        }

        private void Worker_DoWork(object sender, DoWorkEventArgs e)
        {
            GenerationParams parameters = e.Argument as GenerationParams;
            if (parameters == null) return;

            worker.ReportProgress(0, "Starting code generation...");

            // Get template files
            string[] templateFiles = Directory.GetFiles(parameters.TemplateFolder);

            // Check if we have the required template files
            List<string> requiredTemplates = new List<string>
            {
                "BankDtlsPage.xaml",
                "BankDtlsPage.xaml.cs",
                "EditBankPopup.xaml",
                "EditBankPopup.xaml.cs"
            };

            List<string> missingTemplates = new List<string>();
            foreach (string required in requiredTemplates)
            {
                bool found = false;
                foreach (string file in templateFiles)
                {
                    if (Path.GetFileName(file).Equals(required, StringComparison.OrdinalIgnoreCase))
                    {
                        found = true;
                        break;
                    }
                }
                if (!found) missingTemplates.Add(required);
            }

            if (missingTemplates.Count > 0)
            {
                worker.ReportProgress(0, "Error: Missing template files:\n" + string.Join("\n", missingTemplates));
                return;
            }

            // Process each template file
            int processedFiles = 0;
            foreach (string templateFile in templateFiles)
            {
                string fileName = Path.GetFileName(templateFile);

                // Only process the 4 required template files
                if (!requiredTemplates.Contains(fileName))
                {
                    worker.ReportProgress(0, $"Skipping non-template file: {fileName}");
                    continue;
                }

                worker.ReportProgress((processedFiles * 25), $"Processing {fileName}...");

                try
                {
                    string content = File.ReadAllText(templateFile);
                    string newContent = ProcessTemplate(content, parameters.TableName, parameters.Columns, fileName);

                    string newFileName = GetNewFileName(fileName, parameters.TableName);
                    string outputPath = Path.Combine(parameters.OutputFolder, newFileName);

                    File.WriteAllText(outputPath, newContent, Encoding.UTF8);

                    worker.ReportProgress(((processedFiles + 1) * 25), $"Generated {newFileName}");
                }
                catch (Exception ex)
                {
                    worker.ReportProgress(0, $"Error processing {fileName}: {ex.Message}");
                }

                processedFiles++;
            }
        }

        private string ProcessTemplate(string content, string tableName, List<TableColumn> columns, string fileName)
        {
            // Replace class names and titles
            content = content.Replace("BankDtlsPage", $"{tableName}Page");
            content = content.Replace("BankDtls", tableName);
            content = content.Replace("EditBankPopup", $"Edit{tableName}Popup");
            content = content.Replace("Bank Details", $"{tableName} Details");
            content = content.Replace("Bank Account", $"{tableName} Record");

            // Replace process names in C# code
            content = content.Replace("GetBankDetails", $"Get{tableName}");
            content = content.Replace("PostBankDetails", $"Post{tableName}");
            content = content.Replace("DeleteBankDetails", $"Delete{tableName}");
            content = content.Replace("GetDynamicSearchResult", $"Get{tableName}SearchResult");

            // For XAML files, replace controls and data grid columns
            if (fileName.EndsWith(".xaml") && !fileName.EndsWith(".xaml.cs"))
            {
                content = ProcessXamlTemplate(content, columns, fileName.Contains("Edit"));
            }
            // For C# code files, replace method names and field references
            else if (fileName.EndsWith(".xaml.cs"))
            {
                content = ProcessCodeTemplate(content, columns, fileName.Contains("Edit"));
            }

            return content;
        }

        private string ProcessXamlTemplate(string content, List<TableColumn> columns, bool isPopup)
        {
            if (isPopup)
            {
                // For EditPopup, replace input controls
                StringBuilder inputControls = new StringBuilder();

                foreach (var column in columns)
                {
                    string controlType = GetControlTypeForColumn(column.ColumnType);

                    inputControls.AppendLine($"\t\t\t\t<!-- {column.Name} -->");

                    if (controlType == "DatePicker")
                    {
                        inputControls.AppendLine($"\t\t\t\t<StackPanel Margin=\"5,5,15,10\" Width=\"250\">");
                        inputControls.AppendLine($"\t\t\t\t\t<TextBlock Text=\"{column.Name} *\" Margin=\"0,0,0,3\" FontWeight=\"Bold\"/>");
                        inputControls.AppendLine($"\t\t\t\t\t<DatePicker x:Name=\"dp{column.Name}\" Height=\"30\" Padding=\"5,0,0,0\"/>");
                        inputControls.AppendLine($"\t\t\t\t</StackPanel>");
                    }
                    else if (controlType == "CheckBox")
                    {
                        inputControls.AppendLine($"\t\t\t\t<StackPanel Margin=\"5,5,15,10\" Width=\"250\">");
                        inputControls.AppendLine($"\t\t\t\t\t<TextBlock Text=\"{column.Name} *\" Margin=\"0,0,0,3\" FontWeight=\"Bold\"/>");
                        inputControls.AppendLine($"\t\t\t\t\t<CheckBox x:Name=\"chk{column.Name}\" Margin=\"5,5,0,0\"/>");
                        inputControls.AppendLine($"\t\t\t\t</StackPanel>");
                    }
                    else if (controlType == "ComboBox")
                    {
                        inputControls.AppendLine($"\t\t\t\t<StackPanel Margin=\"5,5,15,10\" Width=\"250\">");
                        inputControls.AppendLine($"\t\t\t\t\t<TextBlock Text=\"{column.Name} *\" Margin=\"0,0,0,3\" FontWeight=\"Bold\"/>");
                        inputControls.AppendLine($"\t\t\t\t\t<ComboBox x:Name=\"cmb{column.Name}\" Height=\"30\">");
                        inputControls.AppendLine($"\t\t\t\t\t\t<!-- Add ComboBoxItems here -->");
                        inputControls.AppendLine($"\t\t\t\t\t</ComboBox>");
                        inputControls.AppendLine($"\t\t\t\t</StackPanel>");
                    }
                    else
                    {
                        inputControls.AppendLine($"\t\t\t\t<StackPanel Margin=\"5,5,15,10\" Width=\"250\">");
                        inputControls.AppendLine($"\t\t\t\t\t<TextBlock Text=\"{column.Name} *\" Margin=\"0,0,0,3\" FontWeight=\"Bold\"/>");
                        inputControls.AppendLine($"\t\t\t\t\t<TextBox x:Name=\"txt{column.Name}\" Height=\"30\" Padding=\"5,0,0,0\"/>");
                        inputControls.AppendLine($"\t\t\t\t</StackPanel>");
                    }
                }

                // Replace the input controls section
                content = Regex.Replace(content, "<!-- INPUT_CONTROLS -->.*?<!-- END_INPUT_CONTROLS -->",
                    "<!-- INPUT_CONTROLS -->" + inputControls.ToString() + "<!-- END_INPUT_CONTROLS -->",
                    RegexOptions.Singleline);
            }
            else
            {
                // For Page, replace search fields and data grid columns
                StringBuilder searchFields = new StringBuilder();
                StringBuilder dataGridColumns = new StringBuilder();

                // Search fields
                foreach (var column in columns)
                {
                    string controlType = GetControlTypeForColumn(column.ColumnType);

                    searchFields.AppendLine($"\t\t\t\t<!-- {column.Name} -->");
                    searchFields.AppendLine($"\t\t\t\t<StackPanel Margin=\"5,5,15,5\" Width=\"200\">");
                    searchFields.AppendLine($"\t\t\t\t\t<TextBlock Text=\"{column.Name}\" Margin=\"0,0,0,3\"/>");

                    if (controlType == "DatePicker")
                    {
                        searchFields.AppendLine($"\t\t\t\t\t<DatePicker x:Name=\"dp{column.Name}\" Height=\"30\" Padding=\"5,0,0,0\"/>");
                    }
                    else if (controlType == "CheckBox")
                    {
                        searchFields.AppendLine($"\t\t\t\t\t<CheckBox x:Name=\"chk{column.Name}\" Margin=\"5,0,0,0\"/>");
                    }
                    else if (controlType == "ComboBox")
                    {
                        searchFields.AppendLine($"\t\t\t\t\t<ComboBox x:Name=\"cmb{column.Name}\" Height=\"30\">");
                        searchFields.AppendLine($"\t\t\t\t\t\t<!-- Add ComboBoxItems here -->");
                        searchFields.AppendLine($"\t\t\t\t\t</ComboBox>");
                    }
                    else
                    {
                        searchFields.AppendLine($"\t\t\t\t\t<TextBox x:Name=\"txt{column.Name}\" Height=\"30\" Padding=\"5,0,0,0\"/>");
                    }

                    searchFields.AppendLine($"\t\t\t\t</StackPanel>");
                }

                // DataGrid columns (keep Edit and Delete buttons intact)
                dataGridColumns.AppendLine("\t\t\t<!-- Edit and Delete buttons -->");
                dataGridColumns.AppendLine("\t\t\t<DataGridTemplateColumn Header=\"Edit\" Width=\"50\" CanUserSort=\"False\">");
                dataGridColumns.AppendLine("\t\t\t\t<DataGridTemplateColumn.CellTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t\t<DataTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t\t\t<Button Content=\"✎\" Click=\"EditButton_Click\" Style=\"{StaticResource GridButtonStyle}\" Height=\"18\" VerticalAlignment=\"Center\"/>");
                dataGridColumns.AppendLine("\t\t\t\t\t</DataTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t</DataGridTemplateColumn.CellTemplate>");
                dataGridColumns.AppendLine("\t\t\t</DataGridTemplateColumn>");
                dataGridColumns.AppendLine();
                dataGridColumns.AppendLine("\t\t\t<DataGridTemplateColumn Header=\"Delete\" Width=\"50\" CanUserSort=\"False\">");
                dataGridColumns.AppendLine("\t\t\t\t<DataGridTemplateColumn.CellTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t\t<DataTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t\t\t<Button Content=\"✕\" Click=\"DeleteButton_Click\" Style=\"{StaticResource GridButtonStyle}\" Height=\"18\" VerticalAlignment=\"Center\"/>");
                dataGridColumns.AppendLine("\t\t\t\t\t</DataTemplate>");
                dataGridColumns.AppendLine("\t\t\t\t</DataGridTemplateColumn.CellTemplate>");
                dataGridColumns.AppendLine("\t\t\t</DataGridTemplateColumn>");

                // Add table columns
                foreach (var column in columns)
                {
                    if (column.ColumnType.ToLower().Contains("date"))
                    {
                        dataGridColumns.AppendLine($"\t\t\t<DataGridTextColumn Header=\"{column.Name}\" Binding=\"{{Binding {column.Name}, StringFormat={{0:yyyy-MM-dd}}}}\" Width=\"100\"/>");
                    }
                    else if (column.ColumnType.ToLower().Contains("numeric"))
                    {
                        dataGridColumns.AppendLine($"\t\t\t<DataGridTextColumn Header=\"{column.Name}\" Binding=\"{{Binding {column.Name}, StringFormat={{0:N2}}}}\" Width=\"100\"/>");
                    }
                    else
                    {
                        dataGridColumns.AppendLine($"\t\t\t<DataGridTextColumn Header=\"{column.Name}\" Binding=\"{{Binding {column.Name}}}\" Width=\"150\"/>");
                    }
                }

                // Replace the search fields section
                content = Regex.Replace(content, "<!-- SEARCH_FIELDS -->.*?<!-- END_SEARCH_FIELDS -->",
                    "<!-- SEARCH_FIELDS -->" + searchFields.ToString() + "<!-- END_SEARCH_FIELDS -->",
                    RegexOptions.Singleline);

                // Replace the data grid columns section
                content = Regex.Replace(content, "<!-- DATA_GRID_COLUMNS -->.*?<!-- END_DATA_GRID_COLUMNS -->",
                    "<!-- DATA_GRID_COLUMNS -->" + dataGridColumns.ToString() + "<!-- END_DATA_GRID_COLUMNS -->",
                    RegexOptions.Singleline);
            }

            return content;
        }

        private string GetControlTypeForColumn(string columnType)
        {
            columnType = columnType.ToLower();

            if (columnType.Contains("date")) return "DatePicker";
            if (columnType.Contains("bit") || columnType.Contains("bool")) return "CheckBox";
            if (columnType.Contains("smallint")) return "ComboBox";
            return "TextBox";
        }

        private string ProcessCodeTemplate(string content, List<TableColumn> columns, bool isPopup)
        {
            if (isPopup)
            {
                // For EditPopup code-behind, replace field assignments
                StringBuilder loadCode = new StringBuilder();
                StringBuilder saveCode = new StringBuilder();

                // Load data code
                foreach (var column in columns)
                {
                    string controlType = GetControlTypeForColumn(column.ColumnType);

                    if (controlType == "DatePicker")
                    {
                        loadCode.AppendLine($"\t\t\t// Set {column.Name}");
                        loadCode.AppendLine($"\t\t\tif (!string.IsNullOrEmpty(GetStringValue(\"{column.Name}\")))");
                        loadCode.AppendLine($"\t\t\t{{");
                        loadCode.AppendLine($"\t\t\t\tDateTime {column.Name}Date;");
                        loadCode.AppendLine($"\t\t\t\tif (DateTime.TryParse(GetStringValue(\"{column.Name}\"), out {column.Name}Date))");
                        loadCode.AppendLine($"\t\t\t\t{{");
                        loadCode.AppendLine($"\t\t\t\t\tdp{column.Name}.SelectedDate = {column.Name}Date;");
                        loadCode.AppendLine($"\t\t\t\t}}");
                        loadCode.AppendLine($"\t\t\t}}");
                    }
                    else if (controlType == "CheckBox")
                    {
                        loadCode.AppendLine($"\t\t\t// Set {column.Name}");
                        loadCode.AppendLine($"\t\t\tstring {column.Name}Value = GetStringValue(\"{column.Name}\");");
                        loadCode.AppendLine($"\t\t\tif (!string.IsNullOrEmpty({column.Name}Value))");
                        loadCode.AppendLine($"\t\t\t{{");
                        loadCode.AppendLine($"\t\t\t\tchk{column.Name}.IsChecked = {column.Name}Value == \"1\" || {column.Name}Value.Equals(\"true\", StringComparison.OrdinalIgnoreCase);");
                        loadCode.AppendLine($"\t\t\t}}");
                    }
                    else if (controlType == "ComboBox")
                    {
                        loadCode.AppendLine($"\t\t\t// Set {column.Name}");
                        loadCode.AppendLine($"\t\t\tstring {column.Name}Value = GetStringValue(\"{column.Name}\");");
                        loadCode.AppendLine($"\t\t\tif (!string.IsNullOrEmpty({column.Name}Value))");
                        loadCode.AppendLine($"\t\t\t{{");
                        loadCode.AppendLine($"\t\t\t\t// TODO: Set ComboBox selection based on value");
                        loadCode.AppendLine($"\t\t\t}}");
                    }
                    else
                    {
                        loadCode.AppendLine($"\t\t\t// Set {column.Name}");
                        loadCode.AppendLine($"\t\t\ttxt{column.Name}.Text = GetStringValue(\"{column.Name}\");");
                    }
                }

                // Save data code
                foreach (var column in columns)
                {
                    string controlType = GetControlTypeForColumn(column.ColumnType);

                    if (controlType == "DatePicker")
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tif (dp{column.Name}.SelectedDate.HasValue)");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = dp{column.Name}.SelectedDate.Value.ToString(\"yyyy-MM-dd\");");
                        saveCode.AppendLine($"\t\t\t}}");
                        saveCode.AppendLine($"\t\t\telse");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = null;");
                        saveCode.AppendLine($"\t\t\t}}");
                    }
                    else if (controlType == "CheckBox")
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tupdatedData[\"{column.Name}\"] = chk{column.Name}.IsChecked == true ? 1 : 0;");
                    }
                    else if (controlType == "ComboBox")
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tupdatedData[\"{column.Name}\"] = cmb{column.Name}.SelectedValue?.ToString();");
                    }
                    else if (column.ColumnType.ToLower().Contains("int"))
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tint {column.Name}Value;");
                        saveCode.AppendLine($"\t\t\tif (int.TryParse(txt{column.Name}.Text, out {column.Name}Value))");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = {column.Name}Value;");
                        saveCode.AppendLine($"\t\t\t}}");
                        saveCode.AppendLine($"\t\t\telse");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = 0;");
                        saveCode.AppendLine($"\t\t\t}}");
                    }
                    else if (column.ColumnType.ToLower().Contains("numeric"))
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tdecimal {column.Name}Value;");
                        saveCode.AppendLine($"\t\t\tif (decimal.TryParse(txt{column.Name}.Text, out {column.Name}Value))");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = {column.Name}Value;");
                        saveCode.AppendLine($"\t\t\t}}");
                        saveCode.AppendLine($"\t\t\telse");
                        saveCode.AppendLine($"\t\t\t{{");
                        saveCode.AppendLine($"\t\t\t\tupdatedData[\"{column.Name}\"] = 0;");
                        saveCode.AppendLine($"\t\t\t}}");
                    }
                    else
                    {
                        saveCode.AppendLine($"\t\t\t// {column.Name}");
                        saveCode.AppendLine($"\t\t\tupdatedData[\"{column.Name}\"] = txt{column.Name}.Text;");
                    }
                }

                // Replace the load data code section
                content = Regex.Replace(content, "// LOAD_DATA_CODE.*?// END_LOAD_DATA_CODE",
                    "// LOAD_DATA_CODE" + loadCode.ToString() + "// END_LOAD_DATA_CODE",
                    RegexOptions.Singleline);

                // Replace the save data code section
                content = Regex.Replace(content, "// SAVE_DATA_CODE.*?// END_SAVE_DATA_CODE",
                    "// SAVE_DATA_CODE" + saveCode.ToString() + "// END_SAVE_DATA_CODE",
                    RegexOptions.Singleline);
            }
            else
            {
                // For Page code-behind, replace search code
                StringBuilder searchCode = new StringBuilder();

                foreach (var column in columns)
                {
                    string controlType = GetControlTypeForColumn(column.ColumnType);

                    if (controlType == "DatePicker")
                    {
                        searchCode.AppendLine($"\t\t\tAddDoc(\"{column.Name}\", dp{column.Name}.SelectedDate?.ToString(\"yyyy-MM-dd\") ?? \"\");");
                    }
                    else if (controlType == "CheckBox")
                    {
                        searchCode.AppendLine($"\t\t\tAddDoc(\"{column.Name}\", chk{column.Name}.IsChecked == true ? \"1\" : \"0\");");
                    }
                    else if (controlType == "ComboBox")
                    {
                        searchCode.AppendLine($"\t\t\tAddDoc(\"{column.Name}\", cmb{column.Name}.SelectedValue?.ToString() ?? \"\");");
                    }
                    else
                    {
                        searchCode.AppendLine($"\t\t\tAddDoc(\"{column.Name}\", txt{column.Name}.Text.Trim());");
                    }
                }

                // Replace the search code section
                content = Regex.Replace(content, "// SEARCH_CODE.*?// END_SEARCH_CODE",
                    "// SEARCH_CODE" + searchCode.ToString() + "// END_SEARCH_CODE",
                    RegexOptions.Singleline);
            }

            return content;
        }

        private string GetNewFileName(string templateFileName, string tableName)
        {
            if (templateFileName.Equals("BankDtlsPage.xaml", StringComparison.OrdinalIgnoreCase))
                return $"{tableName}Page.xaml";
            else if (templateFileName.Equals("BankDtlsPage.xaml.cs", StringComparison.OrdinalIgnoreCase))
                return $"{tableName}Page.xaml.cs";
            else if (templateFileName.Equals("EditBankPopup.xaml", StringComparison.OrdinalIgnoreCase))
                return $"Edit{tableName}Popup.xaml";
            else if (templateFileName.Equals("EditBankPopup.xaml.cs", StringComparison.OrdinalIgnoreCase))
                return $"Edit{tableName}Popup.xaml.cs";

            return templateFileName;
        }

        private void Worker_ProgressChanged(object sender, ProgressChangedEventArgs e)
        {
            ProgressBar.Value = e.ProgressPercentage;
            string message = e.UserState as string;

            if (!string.IsNullOrEmpty(message))
            {
                StatusTextBlock.Text = message;
                LogListBox.Items.Add($"{DateTime.Now:HH:mm:ss} - {message}");
                if (LogListBox.Items.Count > 0)
                {
                    LogListBox.ScrollIntoView(LogListBox.Items[LogListBox.Items.Count - 1]);
                }
            }

            FooterTextBlock.Text = $"Progress: {e.ProgressPercentage}%";
        }

        private void Worker_RunWorkerCompleted(object sender, RunWorkerCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                StatusTextBlock.Text = $"Error: {e.Error.Message}";
                LogListBox.Items.Add($"{DateTime.Now:HH:mm:ss} - Error: {e.Error.Message}");
            }
            else
            {
                StatusTextBlock.Text = "Code generation completed successfully!";
                LogListBox.Items.Add($"{DateTime.Now:HH:mm:ss} - Code generation completed successfully!");
                MessageBox.Show("Code generation completed successfully!", "Success",
                    MessageBoxButton.OK, MessageBoxImage.Information);
            }

            FooterTextBlock.Text = "Ready";
        }

        private void ClearLogButton_Click(object sender, RoutedEventArgs e)
        {
            LogListBox.Items.Clear();
            StatusTextBlock.Text = "Log cleared";
            LogListBox.Items.Add($"{DateTime.Now:HH:mm:ss} - Log cleared");
        }
    }

    public class GenerationParams
    {
        public string TemplateFolder { get; set; }
        public string OutputFolder { get; set; }
        public string TableName { get; set; }
        public List<TableColumn> Columns { get; set; }
    }

    public class TableColumn
    {
        public string Name { get; set; }
        public string ColumnType { get; set; }
    }
}