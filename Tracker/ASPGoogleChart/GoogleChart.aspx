<%@ Page Title="Game Balancer" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="GoogleChart.aspx.cs" Inherits="ASPGoogleChart.GoogleChart" %>


<asp:Content ID="Content1" ContentPlaceHolderID="MainContent" runat="server">

	<script src="Scripts/jquery-1.7.1.js"></script>
	<script type="text/javascript" src="https://www.google.com/jsapi"></script>

<script>
    var chartData = [];
    google.load("visualization", "1", { packages: ["corechart"] });

    function ValidateForm() {
        setChart();
    }

    function setChart() {
        $(document).ready(function () {
            $.ajax({
                url: "GoogleChart.aspx/GetChartData",
                data: "",
                dataType: "json",
                type: "POST",
                contentType: "application/json; chartset=utf-8",
                success: function (data) {
                    chartData = data.d;
                    drawChart();
                },
                error: function () {
                    alert("Error loading data! Please try again.");
                }
            });
        });
    }

    function graph() {
        var joinedData = google.visualization.arrayToDataTable(chartData[0]);

        for (var i = 0; i <= <%=graphCount%>; i++) {
            var dt = google.visualization.arrayToDataTable(chartData[i]);
            joinedData = google.visualization.data.join(joinedData, dt, 'full', [[0, 0]], [1], [1]);
        }

        console.log(chartData);

        return joinedData;
    }

    function chartType(data, options) {

        console.log('graphType: ' + <%=graphType%>);

        if ( <%=graphType%> == 0) {
            var lineChart = new google.visualization.LineChart(document.getElementById('chart_div'));
            lineChart.draw(data, options);
        }
        else if ( <%=graphType%> == 1) {
            var columnChart = new google.visualization.ColumnChart(document.getElementById('chart_div'));
            columnChart.draw(data, options);
        }
    }

    function toggleFullScreen() {
        var chartElement = document.getElementById('chart_div');
        if (chartElement.requestFullscreen) {
            chartElement.requestFullscreen();
        } else if (chartElement.mozRequestFullScreen) { // Firefox
            chartElement.mozRequestFullScreen();
        } else if (chartElement.webkitRequestFullscreen) { // Chrome, Safari and Opera
            chartElement.webkitRequestFullscreen();
        } else if (chartElement.msRequestFullscreen) { // IE/Edge
            chartElement.msRequestFullscreen();
        }
    }

    function createPanels() {
        $.ajax({
            url: "GoogleChart.aspx/GetChartData",
            type: "POST",
            contentType: "application/json; charset=utf-8",
            dataType: "json",
            success: function () {
            },
            error: function () {
            }
        });
    }

    function drawChart() {

        var options = {
            width: 1240,
            height: 350,
            title: "Data",
            interpolateNulls: true,
            titleTextStyle: { color: '#FFF', fontName: 'Arial', fontSize: 15 },
            legend: { position: 'bottom', textStyle: { color: '#FFF', fontSize: 12 } },
            areaOpacity: 1.0,
            lineWidth: 3,
            pointSize: 3,
            hAxis: {
                title: 'ID',
                textPosition: 'none',
                textStyle: { color: '#FFF' },
                titleTextStyle: { color: '#FFF', italic: false }
            },
            vAxis: {
                title: 'Value',
                textStyle: { color: '#FFF' },
                titleTextStyle: { color: '#FFF', italic: false }
            },
            animation: { duration: 1000, easing: 'out', startup: true },
            colors: ['#00e5dd', '#a213d6', '#d6124d', '#fcb502',
                '#FF6633', '#FFB399', '#FFFF99', '#00B3E6',
                '#E6B333', '#3366E6', '#999966', '#99FF99', '#B34D4D',
                '#80B300', '#809900', '#E6B3B3', '#6680B3', '#66991A',
                '#FF99E6', '#CCFF1A', '#FF1A66', '#E6331A', '#33FFCC',
                '#66994D', '#B366CC', '#4D8000', '#B33300', '#CC80CC',
                '#66664D', '#991AFF', '#E666FF', '#4DB3FF', '#1AB399',
                '#E666B3', '#33991A', '#CC9999', '#B3B31A', '#00E680',
                '#4D8066', '#809980', '#E6FF80', '#1AFF33', '#999933',
                '#FF3380', '#CCCC00', '#66E64D', '#4D80CC', '#9900B3',
                '#E64D66', '#4DB380', '#FF4D4D', '#99E6E6', '#6666FF'],
            backgroundColor: '#505050',
            chartArea: { width: '90%' }
        };

        var data = new google.visualization.DataTable();
        data.addColumn('string', 'Date');
        var legendLabels = [];

        for (var i = 0; i < chartData.length; i++) {
            var dt = google.visualization.arrayToDataTable(chartData[i]);
            data.addColumn('number', dt.getColumnLabel(1));
            legendLabels.push(dt.getColumnLabel(1));
        }

        var maxRows = 0;
        for (var i = 0; i < chartData.length; i++) {
            var dt = google.visualization.arrayToDataTable(chartData[i]);
            maxRows = Math.max(maxRows, dt.getNumberOfRows());
        }

        for (var i = 0; i < maxRows; i++) {
            var row = [dt.getValue(i, 0)];
            for (var j = 0; j < chartData.length; j++) {
                var dt = google.visualization.arrayToDataTable(chartData[j]);
                if (i < dt.getNumberOfRows()) {
                    row.push(dt.getValue(i, 1));
                } else {
                    row.push(null);
                }
            }
            data.addRow(row);
        }

        var chart = chartType(data, options);
        chart.draw(data, options);

        var legend = document.getElementById('chart-legend');
        legend.innerHTML = '';
        for (var i = 0; i < legendLabels.length; i++) {
            var label = document.createElement('div');
            label.innerHTML = legendLabels[i];
            legend.appendChild(label);
        }
    }

    function reloadPage() {
        location.reload();
    }
</script>

<div style="display: flex; justify-content: right">
   <asp:Button ID="Button2" runat="server" OnClick="Button1_Click" Text="Logout" Height="35px" Width="89px" BackColor="#676767" ForeColor="White" />
</div>
<p></p>
<div style="display: flex; justify-content: right">
   <asp:DropDownList ID="DropDownList7" runat="server" OnSelectedIndexChanged="ChangeType" AutoPostBack="True" onchange="reloadPage()" BackColor="#676767" ForeColor="White">
      <asp:ListItem>Line Graph</asp:ListItem>
      <asp:ListItem>Bar Chart</asp:ListItem>
   </asp:DropDownList>
</div>
<div id="chart_container" style="width: 100%;"></div>
<div style="display: flex; justify-content: center;">
   <div id="chart_div"></div>
</div>
<div style="display: flex; justify-content: center;"> </div>
<div class="update-panel-container">
   <asp:UpdatePanel ID="panel2" runat="server">
      <ContentTemplate>
         <h1><%=dateString%></h1>
         <p></p>
         <div style="display: flex; justify-content: center;">
            <asp:Panel ID="DataPanel" runat="server"></asp:Panel>
         </div>
         <p></p>
         <div style="display: flex; justify-content: right;">            
            <asp:Button ID="Button1" runat="server" OnClick="btnUpdate_Table" Text="Update Table" Height="35px" Width="124px" BackColor="#676767" CssClass="auto-style4" ForeColor="White" />
         </div>
         <p></p>
         <div style="background-color: #676767; width: 100%; height: 20px;"></div>
         <p></p>
         <p class="auto-style2">
            <strong>Gather Min/Mid/Max Data:</strong>
         </p>
         <p></p>
         <asp:DropDownList ID="DropDownList8" runat="server" AutoPostBack="True" BackColor="#676767" ForeColor="White" OnSelectedIndexChanged="DrawTableData"></asp:DropDownList>
         <p></p>
         <div style="display: flex; justify-content: center;">
            <asp:Panel ID="Panel7" runat="server"></asp:Panel>
         </div>
         <p></p>
         <div style="display: flex; justify-content: center;">
            <asp:Panel ID="table_string" runat="server"></asp:Panel>
         </div>
         <p></p>
         <div style="display: flex; justify-content: right;">
            <asp:Button ID="Button3" runat="server" BackColor="#676767" ForeColor="White" OnClick="AddNew_Colum" Text="Add New" />
            <asp:Button ID="Button5" runat="server" BackColor="#676767" ForeColor="White" OnClick="DeleteLast_Colum" Text="Remove Last" />
         </div>
         <p></p>
         <div style="display: flex; justify-content: right;">
            <strong style="background-color: #505050">
               <asp:Button ID="Button4" runat="server" BackColor="#676767" CssClass="auto-style4" ForeColor="White" Height="35px" OnClick="btnUpdateResults_Table" Text="Update Results Table" Width="166px" />
            </strong>
         </div>
         <p></p>
         <div style="background-color: #676767; width: 100%; height: 20px;"></div>
         </span>
         <p class="auto-style2">
            <strong>Configure Chart:</strong>
         </p>
         <asp:UpdatePanel ID="UpdatePanel1" runat="server">
               <ContentTemplate>
         <ol class="round">
         <asp:Panel ID="OptionsPanel" runat="server"></asp:Panel>
         </ol>
         </ContentTemplate>
         </asp:UpdatePanel>    
         <div style="display: flex; justify-content: right;">
         <asp:Button ID="AddNew" runat="server" BackColor="#676767" ForeColor="White" OnClick="AddNew_Click" Text="Add New" />
         <asp:Button ID="RemoveLast" runat="server" BackColor="#676767" ForeColor="White" OnClick="RemoveLast_Click" Text="Remove Last" />
         </div>
         <p></p>
         <div style="display: flex; justify-content: right;">
         <asp:Button ID="btnLogin" runat="server" OnClick="btnUpdate_Graph" Text="Update Graph" Height="35px" Width="166px" BackColor="#676767" CssClass="auto-style4" ForeColor="White" />
         </div>
         <p></p>
         <div style="background-color: #676767; width: 100%; height: 20px;"></div>
         <p class="auto-style2">
            <strong>Settings:</strong>
         </p>
         <div>
            <asp:Panel ID="panel1" runat="server" Height="90px">
               <div id="date3">
                  <asp:Panel ID="panel4" runat="server" Height="25px">
                     <asp:CheckBox ID="CheckBox2" runat="server" AutoPostBack="true" Checked="True" ForeColor="White" OnCheckedChanged="CheckBox2_CheckedChanged" Style="font-size: small" />
                     Select Last
                     <asp:TextBox ID="TextBox1" runat="server" BackColor="#676767" ForeColor="White">30</asp:TextBox>
                  </asp:Panel>
                  <asp:Panel ID="panel3" runat="server" Height="25px">
                     <asp:CheckBox ID="CheckBox3" runat="server" AutoPostBack="true" ForeColor="White" OnCheckedChanged="CheckBox3_CheckedChanged" Style="font-size: small" />
                     Select Data From Date
                  </asp:Panel>
                  <asp:Panel ID="panel5" runat="server" Height="25px" Visible="False">
                     <asp:CheckBox ID="CheckBox1" runat="server" AutoPostBack="true" ForeColor="White" OnCheckedChanged="CheckBox1_CheckedChanged" Style="font-size: small" />
                     Select Data Between Two Dates
                  </asp:Panel>
               </div>
            </asp:Panel>
         </div>
         <asp:Panel ID="panel6" runat="server" Visible="False">
            Todays date is:
            <asp:Label ID="lblday" runat="server"></asp:Label>
            <p spellcheck="true">
               First Selected date is:
               <asp:Label ID="lblbday" runat="server"></asp:Label>
               <asp:Label ID="lblbday2" runat="server"></asp:Label>
            <p>
               Select Time
               <asp:DropDownList ID="DropDownList1" runat="server" BackColor="#676767" ForeColor="White" OnSelectedIndexChanged="setTime1">
                  <asp:ListItem>12:00 midnight</asp:ListItem>
                  <asp:ListItem>1:00 AM</asp:ListItem>
                  <asp:ListItem>2:00 AM</asp:ListItem>
                  <asp:ListItem>3:00 AM</asp:ListItem>
                  <asp:ListItem>4:00 AM</asp:ListItem>
                  <asp:ListItem>5:00 AM</asp:ListItem>
                  <asp:ListItem>6:00 AM</asp:ListItem>
                  <asp:ListItem>7:00 AM</asp:ListItem>
                  <asp:ListItem>8:00 AM</asp:ListItem>
                  <asp:ListItem>9:00 AM</asp:ListItem>
                  <asp:ListItem>10:00 AM</asp:ListItem>
                  <asp:ListItem>11:00 AM</asp:ListItem>
                  <asp:ListItem>12:00 PM</asp:ListItem>
                  <asp:ListItem>1:00 PM</asp:ListItem>
                  <asp:ListItem>2:00 PM</asp:ListItem>
                  <asp:ListItem>3:00 PM</asp:ListItem>
                  <asp:ListItem>4:00 PM</asp:ListItem>
                  <asp:ListItem>5:00 PM</asp:ListItem>
                  <asp:ListItem>6:00 PM</asp:ListItem>
                  <asp:ListItem>7:00 PM</asp:ListItem>
                  <asp:ListItem>8:00 PM</asp:ListItem>
                  <asp:ListItem>9:00 PM</asp:ListItem>
                  <asp:ListItem>10:00 PM</asp:ListItem>
                  <asp:ListItem>11:00 PM</asp:ListItem>
               </asp:DropDownList>
               &nbsp;&nbsp; Select Time&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
               <asp:DropDownList ID="DropDownList2" runat="server" BackColor="#676767" ForeColor="White" OnSelectedIndexChanged="setTime2">
                  <asp:ListItem>12:00 midnight</asp:ListItem>
                  <asp:ListItem>1:00 AM</asp:ListItem>
                  <asp:ListItem>2:00 AM</asp:ListItem>
                  <asp:ListItem>3:00 AM</asp:ListItem>
                  <asp:ListItem>4:00 AM</asp:ListItem>
                  <asp:ListItem>5:00 AM</asp:ListItem>
                  <asp:ListItem>6:00 AM</asp:ListItem>
                  <asp:ListItem>7:00 AM</asp:ListItem>
                  <asp:ListItem>8:00 AM</asp:ListItem>
                  <asp:ListItem>9:00 AM</asp:ListItem>
                  <asp:ListItem>10:00 AM</asp:ListItem>
                  <asp:ListItem>11:00 AM</asp:ListItem>
                  <asp:ListItem>12:00 PM</asp:ListItem>
                  <asp:ListItem>1:00 PM</asp:ListItem>
                  <asp:ListItem>2:00 PM</asp:ListItem>
                  <asp:ListItem>3:00 PM</asp:ListItem>
                  <asp:ListItem>4:00 PM</asp:ListItem>
                  <asp:ListItem>5:00 PM</asp:ListItem>
                  <asp:ListItem>6:00 PM</asp:ListItem>
                  <asp:ListItem>7:00 PM</asp:ListItem>
                  <asp:ListItem>8:00 PM</asp:ListItem>
                  <asp:ListItem>9:00 PM</asp:ListItem>
                  <asp:ListItem>10:00 PM</asp:ListItem>
                  <asp:ListItem>11:00 PM</asp:ListItem>
               </asp:DropDownList>
               &nbsp;
            </p>
            <div style="display: flex; justify-content: center;">
               <div id="date1" style="margin-right: 10px;">
                  <asp:Calendar ID="Calendar1" runat="server" BackColor="#676767" BorderColor="White" BorderWidth="1px" Font-Names="Verdana" Font-Size="9pt" ForeColor="#CCCCCC" Height="190px" NextPrevFormat="FullMonth" OnSelectionChanged="Calendar1_SelectionChanged" SelectionMode="DayWeekMonth" Width="350px">
                     <DayHeaderStyle BorderStyle="None" Font-Bold="True" Font-Size="8pt" />
                     <NextPrevStyle Font-Bold="True" Font-Size="8pt" ForeColor="#999999" VerticalAlign="Bottom" />
                     <OtherMonthDayStyle ForeColor="Gray" />
                     <SelectedDayStyle BackColor="#319E96" ForeColor="#676767" />
                     <SelectorStyle BackColor="#666666" />
                     <TitleStyle BackColor="#333333" BorderColor="Black" BorderStyle="Solid" BorderWidth="2px" Font-Bold="True" Font-Size="12pt" ForeColor="White" />
                     <TodayDayStyle BackColor="#FFCC00" ForeColor="White" />
                  </asp:Calendar>
               </div>
               <div id="date2">
                  <asp:Calendar ID="Calendar2" runat="server" BackColor="#676767" BorderColor="White" BorderWidth="1px" Font-Names="Verdana" Font-Size="9pt" ForeColor="#CCCCCC" Height="190px" NextPrevFormat="FullMonth" OnSelectionChanged="Calendar2_SelectionChanged" SelectionMode="DayWeekMonth" Width="350px">
                     <DayHeaderStyle BorderStyle="None" Font-Bold="True" Font-Size="8pt" />
                     <NextPrevStyle Font-Bold="True" Font-Size="8pt" ForeColor="#999999" VerticalAlign="Bottom" />
                     <OtherMonthDayStyle ForeColor="Gray" />
                     <SelectedDayStyle BackColor="#319E96" ForeColor="#676767" />
                     <SelectorStyle BackColor="#666666" />
                     <TitleStyle BackColor="#333333" BorderColor="Black" BorderStyle="Solid" BorderWidth="2px" Font-Bold="True" Font-Size="12pt" ForeColor="White" />
                     <TodayDayStyle BackColor="#FFCC00" ForeColor="White" />
                  </asp:Calendar>
               </div>
            </div>
            </p>
         </asp:Panel>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
         <p>
         </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
             <p>
             </p>
         </p>
      </ContentTemplate>
   </asp:UpdatePanel>
</div>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
<p>&nbsp;</p>
</asp:Content>


<asp:Content ID="Content2" runat="server" ContentPlaceHolderID="HeadContent">
    <style type="text/css">
		
		#date1 {
			font-size: small;
		}
		.auto-style2 {
			font-size: medium;
		}
		.auto-style4 {
            margin-left: 0px;
        }

		#date3 {
			font-size: small;
		}

        .update-panel-container {
                width: 100%;
                justify-content: center;
            }

        .table-cell {
        background-color: #676767;
        color: white;
        }

        .header-cell {
            background-color: #676767;
            color: white;
        }
		</style>
</asp:Content>