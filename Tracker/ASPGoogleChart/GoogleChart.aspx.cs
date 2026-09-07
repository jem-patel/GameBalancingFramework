using System;
using System.Collections.Generic;
using System.Configuration;
using System.Data;
using System.Data.SqlClient;
using System.Diagnostics;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;
using System.Web;
using System.Web.Script.Services;
using System.Web.Services;
using System.Web.UI;
using System.Web.UI.HtmlControls;
using System.Web.UI.WebControls;

namespace ASPGoogleChart
{
    public partial class GoogleChart : System.Web.UI.Page
    {
        public static string date = null;
        public static string date2n;

        public static string time1;
        public static string time2;

        public static bool betweenTwoDates;
        public static bool fromDate;
        public static bool selectLast = true;
        public static int selectLastNumber = 30;
        public static bool doOnce;

        public static string dateString;
        public static string secondDate;
        private SqlConnection conn;
        private DataTable mytable;
        private string hi = "";

        public List<Tuple<string, string>> newTableColumns = new List<Tuple<string, string>>();
        private string[] tableArray;

        public static int graphCount = 0;

        bool doOnceCol;
        bool doOnceTab;

        private static List<string> tabSel = new List<string>();
        private static List<string> colSel = new List<string>();
        private static List<string> dateTimeCol = new List<string>();
        private static List<string> orderBy = new List<string>();

        static Page page;
        static Type type;

        private string database;

        public static int graphType;
        public static int TotalOptions;

        private static HashSet<string> populatedTableList = new HashSet<string>();
        private static HashSet<string> populatedColumList = new HashSet<string>();

        public static string DataTableName { get; private set; }
        public static List<string> TableDataColumNames = new List<string>();
        private const string DropdownIdPrefix = "dropdownTable_";
        private static int dropdownCounter = 0;

        protected void Page_Load(object sender, EventArgs e)
        {
            checkBetweenTwoDates();

            List<object>[] chartData = HttpContext.Current.Application["ChartData"] as List<object>[];

            if (chartData != null)
            {
                if (chartData[0] != null)
                    PopulateDataPanel(chartData);
            }

            UpdateResultsTable();

            if (!IsPostBack)
            {
                InitUpdate();

                if (Session["SelectedGraphType"] != null)
                {
                    graphType = (int)Session["SelectedGraphType"];
                    DropDownList7.SelectedIndex = graphType;
                }
            }
            RecreateTableDropdowns();
            RecreatePanels();
        }

        private void InitUpdate()
        {
            DropDownList8.Items.Clear();
            Dropdown();
            if (tabSel.Count == 0)
                tabSel.Add("");

            if (colSel.Count == 0)
                colSel.Add("");

            if (dateTimeCol.Count == 0)
                dateTimeCol.Add("EntryDateTime");

            if (orderBy.Count == 0)
                orderBy.Add("ID");

            foreach (string t in tables())
            {
                populatedTableList.Add(t);

                if (doOnceTab == false)
                {
                    for (int i = 0; i < tabSel.Count; i++)
                    {
                        tabSel[i] = t;
                    }
                    doOnceTab = true;
                }
            }

            DataTableName = populatedTableList.First();

            foreach (var item in populatedTableList)
            {
                DropDownList8.Items.Add(item);
            }

            foreach (string s in colums(tabSel[0]))
            {
                if (!(s == "EntryDateTime"))
                {
                    populatedColumList.Add(s);

                    if (doOnceCol == false && populatedColumList.Count == 2)
                    {
                        for (int i = 0; i < colSel.Count; i++)
                        {
                            colSel[i] = s;
                        }
                        doOnceCol = true;
                    }
                }
            }

            Calendar1.SelectedDate = DateTime.Now;
            Calendar2.SelectedDate = DateTime.Now;

            date = DateTime.Now.ToString("yyyy-MM-dd");
            date2n = DateTime.Now.ToString("yyyy-MM-dd");

            lblday.Text = DateTime.Now.ToString("yyyy-MM-dd");
            lblbday.Text = Calendar1.SelectedDate.ToString("yyyy-MM-dd");

            DropDownList7.SelectedIndex = graphType;
            page = this;
            type = this.GetType();

            ScriptManager.RegisterStartupScript(page, type, Guid.NewGuid().ToString(), "setChart();", true);
            dateString = "Data";
            doOnce = true;
        }

        protected void RecreateTableDropdowns()
        {
            table_string.Controls.Clear();

            for (int i = 0; i < dropdownCounter+1; i++)
            {
                AddNew_Colum(i);
            }
        }

        protected void GeneratePanels()
        {
            OptionsPanel.Controls.Clear();

            for (int i = 0; i <= graphCount; i++)
            {
                string panelMarkup = GeneratePanel(i);
                Panel panel = new Panel();
                panel.ID = $"Panel_{i}";
                panel.Controls.Add(ParseControl(panelMarkup));
                OptionsPanel.Controls.Add(panel);

                AttachEventHandlers(panel);
                AssignDefaultValues(panel);
            }
        }

        protected void RecreatePanels()
        {
            OptionsPanel.Controls.Clear();

            for (int i = 0; i <= graphCount; i++)
            {
                string panelMarkup = GeneratePanel(i);
                Panel panel = new Panel();
                panel.ID = $"Panel_{i}";
                panel.Controls.Add(ParseControl(panelMarkup));
                OptionsPanel.Controls.Add(panel);

                AttachEventHandlers(panel);

                int panelNumber = ExtractPanelID(panel.ID);

                DropDownList tableNameDropDown = panel.FindControl($"TableName_{panelNumber}") as DropDownList;
                DropDownList columnNameDropDown = panel.FindControl($"ColumnName_{panelNumber}") as DropDownList;
                TextBox dateTimeTextBox = panel.FindControl($"DateTime_{panelNumber}") as TextBox;
                TextBox orderByTextBox = panel.FindControl($"OrderBy_{panelNumber}") as TextBox;

                if (tableNameDropDown != null)
                {
                    tableNameDropDown.SelectedValue = tabSel[ExtractPanelID(tableNameDropDown.ID)];
                }

                if (columnNameDropDown != null)
                {
                    columnNameDropDown.SelectedValue = colSel[ExtractPanelID(columnNameDropDown.ID)];
                }

                if (dateTimeTextBox != null)
                {
                    dateTimeTextBox.Text = dateTimeCol[ExtractPanelID(dateTimeTextBox.ID)];
                }

                if (orderByTextBox != null)
                {
                    orderByTextBox.Text = orderBy[ExtractPanelID(orderByTextBox.ID)];
                }
            }

            updateGraph(date, date2n);
        }

        protected Panel FindPanel(string panelID)
        {
            foreach (Control control in OptionsPanel.Controls)
            {
                if (control is Panel panel && panel.ID == panelID)
                {
                    return panel;
                }
            }
            return null;
        }

        protected void AssignDefaultValues(Panel panel)
        {
            int panelNumber = ExtractPanelID(panel.ID);

            DropDownList tableNameDropDown = panel.FindControl($"TableName_{panelNumber}") as DropDownList;
            DropDownList columnNameDropDown = panel.FindControl($"ColumnName_{panelNumber}") as DropDownList;
            TextBox dateTimeTextBox = panel.FindControl($"DateTime_{panelNumber}") as TextBox;
            TextBox orderByTextBox = panel.FindControl($"OrderBy_{panelNumber}") as TextBox;

            int id = ExtractPanelID(panel.ID);

            if (tableNameDropDown != null)
            {
                if (tabSel.Count <= id)
                {
                    tabSel.Add(populatedTableList.First());
                }
                else
                {
                    if (tabSel[id] != "")
                    {
                        tableNameDropDown.SelectedValue = tabSel[id];
                    }
                }
            }

            if (columnNameDropDown != null)
            {
                if (colSel.Count <= id)
                {
                    colSel.Add(populatedColumList.First());
                }
                else
                {
                    if (colSel[id] != "")
                    {
                        columnNameDropDown.SelectedValue = colSel[id];
                    }
                }
            }

            if (dateTimeTextBox != null)
            {
                if (dateTimeCol.Count <= id)
                {
                    dateTimeCol.Add("EntryDateTime");
                }
                else
                {
                    if (dateTimeCol[id] != "")
                    {
                        dateTimeTextBox.Text = dateTimeCol[id];
                    }
                }
            }

            if (orderByTextBox != null)
            {
                if (orderBy.Count <= id)
                {
                    orderBy.Add("ID");
                }
                else
                {
                    if (orderBy[id] != "")
                    {
                        orderByTextBox.Text = orderBy[id];
                    }
                }
            }
        }

        protected void AssignDefaultValuesTable(DropDownList dropdown)
        {
            int id = ExtractPanelID(dropdown.ID);

            DropDownList columnNameDropDown = table_string.FindControl(dropdown.ID) as DropDownList;

            if (columnNameDropDown != null)
            {
                if (TableDataColumNames.Count <= id)
                {
                    TableDataColumNames.Add(populatedColumList.First());
                }
                else
                {
                    if (TableDataColumNames[id] != "")
                    {
                        columnNameDropDown.SelectedValue = TableDataColumNames[id];
                    }
                }
            }            
        }

        protected void AttachEventHandlersTable(DropDownList dropdown)
        {
            int id = ExtractPanelID(dropdown.ID);

            DropDownList columnNameDropDown = table_string.FindControl(dropdown.ID) as DropDownList;

            if (columnNameDropDown != null)
            {
                columnNameDropDown.SelectedIndexChanged += new EventHandler(Dropdown_SelectedIndexChanged);
                if (TableDataColumNames.Count <= id)
                {
                    TableDataColumNames.Add(populatedColumList.First());
                }
                else
                {
                    columnNameDropDown.SelectedValue = TableDataColumNames[ExtractPanelID(columnNameDropDown.ID)];
                }
            }
        }

        protected void AttachEventHandlers(Panel panel)
        {
            int id = ExtractPanelID(panel.ID);

            DropDownList tableNameDropDown = panel.FindControl($"TableName_{id}") as DropDownList;
            DropDownList columnNameDropDown = panel.FindControl($"ColumnName_{id}") as DropDownList;
            TextBox dateTimeTextBox = panel.FindControl($"DateTime_{id}") as TextBox;
            TextBox orderByTextBox = panel.FindControl($"OrderBy_{id}") as TextBox;

            if (tableNameDropDown != null)
            {
                tableNameDropDown.SelectedIndexChanged += new EventHandler(setTable);
                if (tabSel.Count <= id)
                {
                    tabSel.Add(populatedTableList.First());
                }
                else
                {
                    tableNameDropDown.SelectedValue = tabSel[ExtractPanelID(tableNameDropDown.ID)];
                }

                foreach (var item in populatedTableList)
                {
                    if (!tableNameDropDown.Items.Contains(new ListItem(item)))
                        tableNameDropDown.Items.Add(item);
                }
            }

            if (columnNameDropDown != null)
            {
                columnNameDropDown.SelectedIndexChanged += new EventHandler(setColumn);
                if (colSel.Count <= id)
                {
                    colSel.Add(populatedColumList.First());
                }
                else
                {
                    columnNameDropDown.SelectedValue = colSel[ExtractPanelID(columnNameDropDown.ID)];
                }
                foreach (var item in populatedColumList)
                {
                    if (!columnNameDropDown.Items.Contains(new ListItem(item)))
                        columnNameDropDown.Items.Add(item);
                }
            }

            if (dateTimeTextBox != null)
            {
                if (dateTimeCol.Count <= id)
                {
                    dateTimeCol.Add("EntryDateTime");
                }
                dateTimeTextBox.TextChanged += new EventHandler(DateTime_TextChanged);
            }

            if (orderByTextBox != null)
            {
                if (orderBy.Count <= id)
                {
                    orderBy.Add("ID");
                }
                orderByTextBox.TextChanged += new EventHandler(OrderBy_TextChanged);
            }
        }

        protected void Button1_Click(object sender, EventArgs e)
        {
            Configuration myWebConfig = System.Web.Configuration.WebConfigurationManager.OpenWebConfiguration("~");

            myWebConfig.ConnectionStrings.ConnectionStrings["DefaultConnection"].ConnectionString = "Server=127.0.0.1; database=StaticDungeon; User=admin; Password=admin;";
            myWebConfig.Save();

            Response.Redirect("Default.aspx");
        }

        private int ExtractPanelID(string input)
        {
            int underscoreIndex = input.LastIndexOf("_");
            if (underscoreIndex != -1 && underscoreIndex + 1 < input.Length)
            {
                string numberString = input.Substring(underscoreIndex + 1);
                if (int.TryParse(numberString, out int parsedNumber))
                {
                    return parsedNumber;
                }
            }
            return -1;
        }

        protected void DateTime_TextChanged(object sender, EventArgs e)
        {
            TextBox textBox = (TextBox)sender;
            int id = ExtractPanelID(textBox.ID);
            string enteredDateTime = textBox.Text;
            dateTimeCol[id] = enteredDateTime;
        }

        protected void OrderBy_TextChanged(object sender, EventArgs e)
        {
            TextBox textBox = (TextBox)sender;
            string enteredOrderByOption = textBox.Text;
            int panelNumber = ExtractPanelID(textBox.ID);

            if (panelNumber >= 0 && panelNumber < orderBy.Count)
            {
                orderBy[panelNumber] = enteredOrderByOption;
            }
        }

        protected void ChangeType(object sender, EventArgs e)
        {
            graphType = DropDownList7.SelectedIndex;
            Session["SelectedGraphType"] = graphType;
        }

        protected void AddNew_Click(object sender, EventArgs e)
        {
            graphCount++;
            GeneratePanels();
        }

        protected void RemoveLast_Click(object sender, EventArgs e)
        {
            if (graphCount > 0)
            {
                tabSel.RemoveAt(tabSel.Count - 1);
                colSel.RemoveAt(colSel.Count - 1);
                dateTimeCol.RemoveAt(dateTimeCol.Count - 1);
                orderBy.RemoveAt(orderBy.Count - 1);
                graphCount--;
                GeneratePanels();
            }
        }

        protected string GeneratePanel(int panelNumber)
        {
            List<string> colors = new List<string>
            {
                "#00e5dd", "#a213d6", "#d6124d", "#fcb502",
                "#FF6633", "#FFB399", "#FFFF99", "#00B3E6",
                "#E6B333", "#3366E6", "#999966", "#99FF99", "#B34D4D",
                "#80B300", "#809900", "#E6B3B3", "#6680B3", "#66991A",
                "#FF99E6", "#CCFF1A", "#FF1A66", "#E6331A", "#33FFCC",
                "#66994D", "#B366CC", "#4D8000", "#B33300", "#CC80CC",
                "#66664D", "#991AFF", "#E666FF", "#4DB3FF", "#1AB399",
                "#E666B3", "#33991A", "#CC9999", "#B3B31A", "#00E680",
                "#4D8066", "#809980", "#E6FF80", "#1AFF33", "#999933",
                "#FF3380", "#CCCC00", "#66E64D", "#4D80CC", "#9900B3",
                "#E64D66", "#4DB380", "#FF4D4D", "#99E6E6", "#6666FF"
            };

            string panelColor = colors[panelNumber % colors.Count];
            string textColor = GetContrastColor(panelColor);

            return $@"
            <li class=""{GetPanelClass(panelNumber)}"">
                <span style=""display: inline-block; width: 10px; height: 10px; margin-right: 5px; vertical-align: middle; background-color: {panelColor};""></span>
                <span style=""color: #fff;"">Table:</span>
                <asp:DropDownList ID=""TableName_{panelNumber}"" runat=""server"" CssClass=""dropdown-color"" style=""background-color: #676767; color: #fff;"" AutoPostBack=""True"" OnSelectedIndexChanged=""setTable""></asp:DropDownList>
                &nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; 
                <span style=""color: #fff;"">Column:</span>
                <asp:DropDownList ID=""ColumnName_{panelNumber}"" runat=""server"" CssClass=""dropdown-color"" style=""background-color: #676767; color: #fff;"" AutoPostBack=""True"" OnSelectedIndexChanged=""setColumn""></asp:DropDownList>
                &nbsp;&nbsp;&nbsp;
                <span style=""color: #fff;"">DateTime:</span>
                <asp:TextBox ID=""DateTime_{panelNumber}"" runat=""server"" CssClass=""dropdown-color"" style=""background-color: #676767; color: #fff;"" Height=""16px"" Width=""100px"" placeholder=""ServerTime"" OnTextChanged=""DateTime_TextChanged"">EntryDateTime</asp:TextBox>
                &nbsp;&nbsp;&nbsp;&nbsp;Order By: &nbsp;&nbsp;&nbsp;
                <asp:TextBox ID=""OrderBy_{panelNumber}"" runat=""server"" CssClass=""dropdown-color"" style=""background-color: #676767; color: #fff;"" Height=""16px"" Width=""25px"" placeholder=""ID"" OnTextChanged=""OrderBy_TextChanged"">ID</asp:TextBox>
                <br />
                <br />
            </li>";
        }

        private string GetContrastColor(string backgroundColor)
        {
            int r = int.Parse(backgroundColor.Substring(1, 2), System.Globalization.NumberStyles.HexNumber);
            int g = int.Parse(backgroundColor.Substring(3, 2), System.Globalization.NumberStyles.HexNumber);
            int b = int.Parse(backgroundColor.Substring(5, 2), System.Globalization.NumberStyles.HexNumber);

            double luminance = (0.299 * r + 0.587 * g + 0.114 * b) / 255;

            return luminance > 0.5 ? "#000000" : "#FFFFFF";
        }

        protected void PopulateDataPanel(List<object>[] chartData)
        {
            DataPanel.Controls.Clear();

            var tableData = new StringBuilder();
            tableData.AppendLine("<div id=\"table_div\"></div>");

            var literalControl = new LiteralControl(tableData.ToString());
            DataPanel.Controls.Add(literalControl);

            var script = new StringBuilder();
            script.AppendLine("<script type=\"text/javascript\">");
            script.AppendLine("google.charts.load('current', {packages: ['table']});");
            script.AppendLine("google.charts.setOnLoadCallback(drawTable);");
            script.AppendLine("function drawTable() {");
            script.AppendLine("  var data = new google.visualization.DataTable();");
            script.AppendLine("  data.addColumn('string', 'Label');");
            script.AppendLine("  data.addColumn('number', 'Min');");
            script.AppendLine("  data.addColumn('number', 'Median');");
            script.AppendLine("  data.addColumn('number', 'Max');");
            script.AppendLine("  data.addRows([");

            for (int i = 0; i < chartData.Length; i++)
            {
                string column = "";
                double minValue = double.MaxValue;
                double maxValue = double.MinValue;
                double medianValue = 0.0;

                foreach (var dataPointsArray in chartData[i])
                {
                    if (dataPointsArray is object[] dataPoints)
                    {
                        foreach (var dataPoint in dataPoints)
                        {
                            if (dataPoint is double)
                            {
                                double value = (double)dataPoint;
                                minValue = Math.Min(minValue, value);
                                maxValue = Math.Max(maxValue, value);
                            }
                            else if (dataPoint is string)
                            {
                                if (colSel.Contains((string)dataPoint))
                                    column = (string)dataPoint;
                            }
                        }
                    }
                }

                if (!string.IsNullOrEmpty(column))
                {
                    medianValue = (minValue + maxValue) / 2.0;
                    string formattedColumn = FormatColumnName(column);

                    script.AppendLine($"    ['{formattedColumn}', {minValue}, {medianValue}, {maxValue}],");
                }
            }

            script.Length -= 3;
            script.AppendLine("  ]);");
            script.AppendLine("  var table = new google.visualization.Table(document.getElementById('table_div'));");
            script.AppendLine("  table.draw(data, { showRowNumber: false, allowHtml: true, cssClassNames: { tableCell: 'table-cell', headerCell: 'header-cell' } });");
            script.AppendLine("}");
            script.AppendLine("</script>");

            ScriptManager.RegisterStartupScript(this, GetType(), "DataPanelScript", script.ToString(), false);
        }

        private static string FormatColumnName(string column)
        {
            if (string.IsNullOrWhiteSpace(column))
                return string.Empty;

            var textInfo = CultureInfo.InvariantCulture.TextInfo;

            // Split camelCase, replace underscores, lowercase, and title case
            var spaced = Regex.Replace(column, @"(?<!^)(?=[A-Z])", " ")
                               .Replace("_", " ")
                               .ToLower()
                               .Trim();

            return textInfo.ToTitleCase(spaced);
        }

        protected void PopulateTablePanel(List<string> columns)
        {
            string connectionString = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;

            StringBuilder displayColumns = new StringBuilder();
            foreach (string column in populatedColumList)
            {
                displayColumns.Append(column + ", ");
            }
            displayColumns.Length -= 2;

            StringBuilder columnSum = new StringBuilder();
            foreach (string column in columns)
            {
                columnSum.Append(column + " + ");
            }
            columnSum.Length -= 3;

            string query = $"SELECT {displayColumns} FROM (SELECT *, ROW_NUMBER() OVER (ORDER BY ({columnSum})) AS row_number, COUNT(*) OVER () AS total_rows FROM {DataTableName}) subquery WHERE row_number = 1 OR row_number = (total_rows + 1) / 2 OR row_number = total_rows";

            List<object>[] chartData = GetDataFromQuery(connectionString, query);

            Panel7.Controls.Clear();

            var tableData = new StringBuilder();
            tableData.AppendLine("<div id=\"tableRes_div\"></div>");

            var literalControl = new LiteralControl(tableData.ToString());
            Panel7.Controls.Add(literalControl);

            StringBuilder script = new StringBuilder();
            script.AppendLine("<script type=\"text/javascript\">");
            script.AppendLine("google.charts.load('current', {packages: ['table']});");
            script.AppendLine("google.charts.setOnLoadCallback(drawResultsTable);");
            script.AppendLine("function drawResultsTable() {");
            script.AppendLine("  var data = new google.visualization.DataTable();");
            script.AppendLine("  data.addColumn('string', 'Label');");
            foreach (string column in populatedColumList)
            {
                string formattedColumn = FormatColumnName(column);
                script.AppendLine($"  data.addColumn('number', '{formattedColumn}');");
            }

            script.AppendLine("  data.addRows([");

            string[] types = { "min", "mid", "max" };

            int j = 0;

            for (int i = 0; i < chartData.Length; i++)
            {
                foreach (var dataPointsArray in chartData[i])
                {
                    StringBuilder rowData = new StringBuilder();
                    rowData.Append($"'{types[j]}', ");
                    j++;

                    if (dataPointsArray is object[] dataPoints)
                    {
                        foreach (var dataPoint in dataPoints)
                        {
                            rowData.Append($"{dataPoint}, ");
                        }

                        rowData.Length -= 2;
                        script.AppendLine($"    [{rowData}],");
                    }
                }
            }

            script.Length -= 3;
            script.AppendLine(" ]);");

            script.AppendLine("  var table = new google.visualization.Table(document.getElementById('tableRes_div'));");
            script.AppendLine("  table.draw(data, { showRowNumber: false, allowHtml: true, cssClassNames: { tableCell: 'table-cell', headerCell: 'header-cell' } });");
            script.AppendLine("}");
            script.AppendLine("</script>");

            ScriptManager.RegisterStartupScript(this, GetType(), "TablePanelScript", script.ToString(), false);
        }

        protected List<object>[] GetDataFromQuery(string connectionString, string query)
        {
            List<object>[] chartData;

            using (SqlConnection connection = new SqlConnection(connectionString))
            {
                SqlCommand command = new SqlCommand(query, connection);
                connection.Open();

                SqlDataReader reader = command.ExecuteReader();

                var dataPoints = new List<object>();
                while (reader.Read())
                {
                    var row = new object[reader.FieldCount];
                    reader.GetValues(row);
                    dataPoints.Add(row);
                }

                reader.Close();

                chartData = new List<object>[1];
                chartData[0] = dataPoints;
            }

            return chartData;
        }

        protected double CalculateMedian(List<double> values)
        {
            int count = values.Count;
            values.Sort();

            if (count % 2 == 0)
            {
                int middleIndex = count / 2;
                return (values[middleIndex - 1] + values[middleIndex]) / 2;
            }
            else
            {
                int middleIndex = count / 2;
                return values[middleIndex];
            }
        }

        [WebMethod]
        public static List<object>[] GetChartData()
        {
            Page page = HttpContext.Current.Handler as Page;

            List<object>[] charData = new List<object>[graphCount + 1];

            for (int i = 0; i <= graphCount; i++)
            {
                string query = $"SELECT TOP {selectLastNumber} ";

                query += $"{dateTimeCol[i]}, {colSel[i]} FROM {tabSel[i]} ";

                if (fromDate || betweenTwoDates)
                {
                    query += $" WHERE {dateTimeCol[i]} ";

                    if (date == null || date2n == null)
                    {
                        query += $"BETWEEN '{DateTime.Now.ToString("yyyy-MM-dd")} 00:00:00.00' AND '{DateTime.Now.ToString("yyyy-MM-dd")}' 23:59:59.999 '";
                    }
                    else
                    {
                        if (time1 == null)
                        {
                            time1 = "00:00:00.00";
                        }
                        if (time2 == null)
                        {
                            time2 = "23:59:59.999";
                        }

                        query += $"BETWEEN '{date} {time1}' AND '{date2n} {time2}' ";
                    }
                }

                query += $"ORDER BY {orderBy[i]}";

                string connectionString = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
                List<object> chartData = new List<object>();

                chartData.Add(new object[]
                {
                    dateTimeCol[i], colSel[i]
                });

                try
                {
                    using (SqlConnection con = new SqlConnection(connectionString))
                    {
                        using (SqlCommand cmd = new SqlCommand(query, con))
                        {
                            cmd.CommandType = CommandType.Text;
                            con.Open();

                            using (SqlDataReader sdr = cmd.ExecuteReader())
                            {
                                while (sdr.Read())
                                {
                                    string dateTimeValue = sdr[dateTimeCol[i]] != DBNull.Value ? sdr[dateTimeCol[i]].ToString() : string.Empty;
                                    double colValue = sdr[colSel[i]] != DBNull.Value ? Convert.ToDouble(sdr[colSel[i]]) : 0.0;

                                    chartData.Add(new object[]
                                    {
                                        dateTimeValue, colValue
                                    });
                                }
                            }
                        }
                    }

                    charData[i] = (chartData);
                }
                catch (SqlException e)
                {
                    Console.WriteLine("SqlException: " + e.Message);
                    popUp();
                }
                catch (Exception e)
                {
                    Console.WriteLine("Exception: " + e.Message);
                    popUp();
                }
            }

            HttpContext.Current.Application["ChartData"] = charData;

            return charData;
        }


        private static void popUp()
        {
            ScriptManager.RegisterClientScriptBlock(page, type, "alertMessage", "alert('Failed To Update. Check Settings.')", true);
        }

        protected string GetPanelClass(int panelNumber)
        {
            if (panelNumber % 2 == 0)
            {
                return "two";
            }
            else
            {
                return "three";
            }
        }

        protected void Calendar1_SelectionChanged(object sender, EventArgs e)
        {
            lblday.Text = Calendar1.TodaysDate.ToString("yyyy-MM-dd");
            lblbday.Text = Calendar1.SelectedDate.ToString("yyyy-MM-dd");

        }

        protected void Calendar2_SelectionChanged(object sender, EventArgs e)
        {
            lblday.Text = Calendar2.TodaysDate.ToString("yyyy-MM-dd");
            lblbday2.Text = "Second selected Date is: " + Calendar2.SelectedDate.ToString("yyyy-MM-dd");

        }

        protected void CheckBox1_CheckedChanged(object sender, EventArgs e)
        {
            checkBetweenTwoDates();
        }
        protected void CheckBox2_CheckedChanged(object sender, EventArgs e)
        {
            checkSelectLast();
        }

        protected void CheckBox3_CheckedChanged(object sender, EventArgs e)
        {
            checkFromDate();
        }

        protected void btnUpdate_Graph(object sender, EventArgs e)
        {
            if (fromDate)
            {
                if (betweenTwoDates)
                    updateGraph(Calendar1.SelectedDate.ToString("yyyy-MM-dd"), Calendar2.SelectedDate.ToString("yyyy-MM-dd"));
                else
                    updateGraph(Calendar1.SelectedDate.ToString("yyyy-MM-dd"), "none");
            }
            else
            {
                updateGraph();
            }
        }

        protected void btnUpdate_Table(object sender, EventArgs e)
        {
            updateTable();
        }

        protected void btnUpdateResults_Table(object sender, EventArgs e)
        {
            UpdateResultsTable();
        }

        protected void UpdateResultsTable()
        {
            if (TableDataColumNames == null)
                return;

            if (TableDataColumNames.Count > 0)
                PopulateTablePanel(TableDataColumNames);
        }

        protected void AddNew_Colum(object sender, EventArgs e)
        {
            dropdownCounter++;
            AddNew_Colum(dropdownCounter);
        }

        protected void DeleteLast_Colum(object sender, EventArgs e)
        {
            if (dropdownCounter > 0)
            {
                TableDataColumNames.RemoveAt(TableDataColumNames.Count - 1);
                table_string.Controls.RemoveAt(table_string.Controls.Count - 1);
                dropdownCounter--;
            }
        }

        protected DropDownList AddNew_Colum(int i)
        {
            List<DropDownList> dropdowns = new List<DropDownList>();

            var containerDiv = new HtmlGenericControl("div");
            containerDiv.Style.Add("display", "inline-block");
            containerDiv.Style.Add("padding-right", "11.2px");
            containerDiv.Style.Add("padding-left", "11.2px");
            containerDiv.Style.Add("padding-top", "10px");

            DropDownList dropdown = new DropDownList();
            dropdown.ID = $"{DropdownIdPrefix}{i}";
            dropdown.CssClass = "dropdown-color";
            dropdown.Style.Add("background-color", "#676767");
            dropdown.Style.Add("color", "#fff");
            dropdown.AutoPostBack = true;
            dropdown.SelectedIndexChanged += Dropdown_SelectedIndexChanged;

            foreach (var item in populatedColumList)
            {
                dropdown.Items.Add(item);
            }

            containerDiv.Controls.Add(dropdown);

            table_string.Controls.Add(containerDiv);
            AttachEventHandlersTable(dropdown);
            AssignDefaultValuesTable(dropdown);

            dropdowns.Add(dropdown);

            return dropdown;
        }


        protected void Dropdown_SelectedIndexChanged(object sender, EventArgs e)
        {
            DropDownList dropdown = (DropDownList)sender;
            int id = ExtractPanelID(dropdown.ID);
            string selectedColumnName = dropdown.SelectedItem.Value;
            TableDataColumNames[id] = selectedColumnName;
        }

        protected void DrawTableData(object sender, EventArgs e)
        {
            DataTableName = DropDownList8.SelectedValue;
        }

        protected void setTime1(object sender, EventArgs e)
        {
            switchDropdown(DropDownList1.SelectedValue, 1);
        }

        protected void setTime2(object sender, EventArgs e)
        {
            switchDropdown(DropDownList2.SelectedValue, 2);
        }

        protected void setTable(object sender, EventArgs e)
        {
            DropDownList dropdown = (DropDownList)sender;
            int id = ExtractPanelID(dropdown.ID);
            string selectedTableName = dropdown.SelectedItem.Value;

            if (populatedTableList.Contains(selectedTableName))
            {
                tabSel[id] = selectedTableName;
                ContentPlaceHolder contentPlaceHolder = (ContentPlaceHolder)dropdown.NamingContainer;
                Panel panel = null;

                while (contentPlaceHolder != null)
                {
                    panel = contentPlaceHolder.Parent as Panel;
                    if (panel != null)
                    {
                        break;
                    }

                    contentPlaceHolder = contentPlaceHolder.Parent as ContentPlaceHolder;
                }

                if (panel != null)
                {
                    DropDownList dropdownColumn = panel.FindControl($"ColumnName_{id}") as DropDownList;
                    if (dropdownColumn != null)
                    {
                        updateColumns(dropdownColumn, tabSel[id]);
                    }
                }
            }
            else
            {
                dropdown.SelectedIndex = 0;
            }
        }

        protected void setColumn(object sender, EventArgs e)
        {
            DropDownList dropdown = (DropDownList)sender;
            int id = ExtractPanelID(dropdown.ID);
            string selectedColumnName = dropdown.SelectedItem.Value;
            colSel[id] = selectedColumnName;
        }

        void switchDropdown(string d, int i)
        {
            switch (d)
            {
                case "1:00 AM":
                    timeSet(i, "01");
                    break;
                case "2:00 AM":
                    timeSet(i, "02");
                    break;
                case "3:00 AM":
                    timeSet(i, "03");
                    break;
                case "4:00 AM":
                    timeSet(i, "04");
                    break;
                case "5:00 AM":
                    timeSet(i, "05");
                    break;
                case "6:00 AM":
                    timeSet(i, "06");
                    break;
                case "7:00 AM":
                    timeSet(i, "07");
                    break;
                case "8:00 AM":
                    timeSet(i, "08");
                    break;
                case "9:00 AM":
                    timeSet(i, "09");
                    break;
                case "10:00 AM":
                    timeSet(i, "10");
                    break;
                case "11:00 AM":
                    timeSet(i, "11");
                    break;
                case "12:00 PM":
                    timeSet(i, "12");
                    break;
                case "1:00 PM":
                    timeSet(i, "13");
                    break;
                case "2:00 PM":
                    timeSet(i, "14");
                    break;
                case "3:00 PM":
                    timeSet(i, "15");
                    break;
                case "4:00 PM":
                    timeSet(i, "16");
                    break;
                case "5:00 PM":
                    timeSet(i, "17");
                    break;
                case "6:00 PM":
                    timeSet(i, "18");
                    break;
                case "7:00 PM":
                    timeSet(i, "19");
                    break;
                case "8:00 PM":
                    timeSet(i, "20");
                    break;
                case "9:00 PM":
                    timeSet(i, "21");
                    break;
                case "10:00 PM":
                    timeSet(i, "22");
                    break;
                case "11:00 PM":
                    timeSet(i, "23");
                    break;
                case "12:00 midnight":
                    if (i == 1)
                    {
                        time1 = "00:00:00.00";
                        lblbday.Text = time1;
                    }
                    else if (i == 2)
                    {
                        time2 = "23:59:59.999";
                        if (betweenTwoDates == true)
                        {
                            lblbday2.Text = "Second selected Date is: " + time2;

                        }
                        else
                        {
                            lblbday2.Text = "";

                        }
                    }
                    break;
            }
        }

        void timeSet(int i, string num)
        {
            if (i == 1)
            {
                time1 = num + ":00:00.00";
                lblbday.Text = time1;

            }
            else if (i == 2)
            {
                time2 = num + ":00:00.00";

                if (betweenTwoDates == true)
                {
                    lblbday2.Text = "Second selected Date is: " + time2;

                }
                else
                {
                    lblbday2.Text = "";

                }

            }
        }

        protected void updateGraph(string date1 = null, string date2 = null)
        {
            dateString = "Data retrieved";
            if (betweenTwoDates == false)
            {
                date = date1;
                date2n = date1;
                if (fromDate)
                    dateString += " for " + date;
            }
            else
            {
                date = date1;
                date2n = date2;
                dateString += " between " + date + " and " + date2;

            }

            dateString += $" for last {selectLastNumber} entries";

            GetChartData();

            ScriptManager.RegisterStartupScript(this, this.GetType(), "chart", "setChart();", true);
            ScriptManager.RegisterStartupScript(this, this.GetType(), "chart", "changeRange();", true);
        }

        protected void updateTable(string date1 = null, string date2 = null)
        {
            PopulateDataPanel(GetChartData());
        }

        private bool checkSelectLast()
        {
            if (CheckBox2.Checked == true)
            {
                if (TextBox1.Text == "" || TextBox1.Text == null)
                    TextBox1.Text = "30";

                bool success = int.TryParse(TextBox1.Text, out selectLastNumber);

                if (!success)
                {
                    if (TextBox1.Text == "" || TextBox1.Text == null)
                        TextBox1.Text = "30";
                    selectLastNumber = 30;
                }

                selectLast = true;
                return true;
            }
            else
            {
                selectLast = false;
                selectLastNumber = 100;
                return false;
            }
        }

        private bool checkFromDate()
        {
            if (CheckBox3.Checked == true)
            {
                fromDate = true;
                panel6.Visible = true;
                panel5.Visible = true;
                return true;
            }
            else
            {
                fromDate = true;
                panel6.Visible = false;
                Calendar2.Visible = false;
                panel5.Visible = false;
                secondDate = "";
                lblbday2.Text = "";
                betweenTwoDates = false;
                return false;
            }
        }

        private bool checkBetweenTwoDates()
        {
            if (CheckBox1.Checked == true)
            {
                Calendar2.Visible = true;
                secondDate = "Select Second Date";

                lblbday2.Text = "Second selected Date is: " + Calendar2.SelectedDate.ToString("yyyy-MM-dd");

                betweenTwoDates = true;
                return true;
            }
            else
            {
                Calendar2.Visible = false;
                secondDate = "";
                lblbday2.Text = "";

                betweenTwoDates = false;
                return false;
            }
        }

        void Dropdown()
        {
            string connectionString = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            string query = getListColums();

            try
            {
                conn = new SqlConnection(connectionString);
                SqlCommand cmd = new SqlCommand(query, conn);
                conn.Open();

                mytable = new DataTable();
                mytable.Locale = System.Globalization.CultureInfo.InvariantCulture;

                SqlDataAdapter table1 = new SqlDataAdapter(cmd);

                table1.Fill(mytable);

                for (int j = 0; j < mytable.Rows.Count; j++)
                {
                    for (int i = 0; i < mytable.Columns.Count; i++)
                    {
                        if (hi != "")
                        {
                            newTableColumns.Add(new Tuple<string, string>(hi, mytable.Rows[j].ItemArray[i].ToString()));

                            hi = "";
                        }
                        else
                        {
                            hi = mytable.Rows[j].ItemArray[i].ToString();
                        }
                    }
                }

                conn.Close();
            }
            catch (InvalidCastException e)
            {
                if (e.Source != null)
                    Console.WriteLine("IOException source: {0}", e.Source);
            }

        }

        string[] tables()
        {

            if (mytable != null && mytable.Rows.Count > 0)
            {
                DataView view = mytable.DefaultView;
                DataTable newTable = new DataTable();
                newTable = view.ToTable("UniqueLastNames", true, "TableName");
                string[] arrray = newTable.Rows.OfType<DataRow>().Select(k => k[0].ToString()).ToArray();
                tableArray = new string[arrray.Length];
                tableArray = arrray;
                return tableArray;
            }
            else
            {
                return null;
            }
        }

        string getListColums()
        {

            string conString = System.Configuration.ConfigurationManager.ConnectionStrings["DefaultConnection"].ConnectionString;
            string[] words = conString.Split(' ');

            database = words[1];

            database = database.Replace("database=", "");
            database = database.Replace(";", "");
            Debug.WriteLine(database);

            return
            "USE " + database + " " +
            "SELECT t.name AS TableName, c.Name AS ColumnName " +
            "FROM sys.tables t " +
            "INNER join sys.columns c " +
            "ON t.object_id = c.object_id " +
            "ORDER BY t.name, c.column_id";
        }

        string[] colums(string table)
        {
            if (mytable != null && newTableColumns.Count > 0)
            {
                List<string> colss = new List<string>();

                for (int i = 0; i < newTableColumns.Count; i++)
                {
                    if (newTableColumns[i].First == table)
                    {
                        colss.Add(newTableColumns[i].Second);
                    }
                }

                string[] arrray = colss.ToArray();

                return arrray;
            }
            else
            {
                return null;
            }
        }

        void updateColumns(DropDownList d, string table)
        {
            d.Items.Clear();

            foreach (string s in colums(table))
            {
                d.Items.Add(s);
            }
        }

        public class Tuple<T1, T2>
        {
            public T1 First { get; private set; }
            public T2 Second { get; private set; }
            internal Tuple(T1 first, T2 second)
            {
                First = first;
                Second = second;
            }
        }

        public static class Tuple
        {
            public static Tuple<T1, T2> New<T1, T2>(T1 first, T2 second)
            {
                var tuple = new Tuple<T1, T2>(first, second);
                return tuple;
            }
        }
    }
}