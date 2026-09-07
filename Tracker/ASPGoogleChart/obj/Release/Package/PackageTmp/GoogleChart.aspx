<%@ Page Title="Unacidium Tracker" Language="C#" MasterPageFile="~/Site.Master" AutoEventWireup="true" CodeBehind="GoogleChart.aspx.cs" Inherits="ASPGoogleChart.GoogleChart" %>


<asp:Content ID="Content1" ContentPlaceHolderID="MainContent" runat="server">

	<script src="Scripts/jquery-1.7.1.js"></script>
    <script type="text/javascript" src="https://www.google.com/jsapi"></script>

    <script>
        var chartData; 
        google.load("visualization", "1", { packages: ["corechart"] });

		function setChart()
		{
			$(document).ready(function () {

				$.ajax({
					url: "GoogleChart.aspx/GetChartData",
					data: "",
					dataType: "json",
					type: "POST",
					contentType: "application/json; chartset=utf-8",
					success: function (data) {
						chartData = data.d;
					},
					error: function () {
						alert("Error loading data! Please try again.");
					}
				}).done(function () {
					google.setOnLoadCallback(drawChart);
					drawChart();
				});
			});
		}

		function drawChart() {
		var draw = 0; 
		var title = '';
		var data = google.visualization.arrayToDataTable(chartData);  
			
		if (data.getNumberOfRows() != 0)
		{ 
			var data = google.visualization.arrayToDataTable(chartData);
			
			draw = 3;
			title = 'Data';
		}
		else
		{
			var data = google.visualization.arrayToDataTable([
					['date', title],
					['1',  2],
					['2',  4],
					['3',  7],
					['4',  10]
			]);
			draw = 0;
		}			

			var options = {
				series: {
					0: { color: '#7eb8bf' },
				},
            title: "Data Retrieved",
            titleTextStyle: { color: '#FFF', fontName: 'Arial', fontSize: 15 },
            legend: { position: 'bottom', textStyle: { color: '#FFF' }},
            areaOpacity: 1.0,
			lineWidth: draw,
			pointSize: draw,
			hAxis: {  title: 'Time', textStyle: { color: '#FFF' }, titleTextStyle: { color: '#FFF', italic: false, } },
            vAxis: {  title: 'Date', textStyle: { color: '#FFF' }, titleTextStyle: { color: '#FFF', italic: false, } },
            animation: { duration: 1000, easing: 'out',startup: true },
            colors: ['#e0440e'],
			backgroundColor: '#505050',
			};
	
        var lineChart = new google.visualization.LineChart(document.getElementById('chart_div'));
			lineChart.draw(data, options);		

		}

    </script>

    <div id="chart_div" style="width: 950px; height:250px">
		
    </div>    
		<asp:UpdatePanel ID="panel2" runat="server"><ContentTemplate>
					<h1><%=dateString%></h1> 

				<p style="background-color: #666666">&nbsp;</p>
					<span class="auto-style1"><strong>SETTINGS:&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;
					<asp:Button ID="btnLogin" runat="server" OnClick="btnLogin_Click" Text="Update" />
					<asp:Button ID="Button2" runat="server" OnClick="Button1_Click" Text="Logout" />
					</strong> </span> 
				<p>&nbsp;</p>

	 <asp:UpdatePanel ID="UpdatePanel1" runat="server">
            <ContentTemplate>         
				Select Table: 
					<asp:DropDownList id="DropdownTable" runat="server" AutoPostBack="True" onselectedindexchanged="setTable">
				</asp:DropDownList>
					&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; Select Column: <asp:DropDownList id="DropdownColumn" runat="server" AutoPostBack="True" onselectedindexchanged="setColumn">
					</asp:DropDownList>       		   
					

            	&nbsp;&nbsp;&nbsp;DateTime Column:&nbsp;
				<asp:TextBox ID="TextBox1" runat="server" Height="16px" placeholder="ServerDate" OnTextChanged="TextBox1_TextChanged" Width="136px"></asp:TextBox>
				&nbsp;&nbsp;&nbsp;&nbsp;Order By: &nbsp;&nbsp;&nbsp;<asp:TextBox ID="TextBox2" runat="server" Height="16px" placeholder="ID" OnTextChanged="TextBox2_TextChanged" Width="136px"></asp:TextBox>
				&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;

					

            </ContentTemplate>
        </asp:UpdatePanel>	
		<div id="date1"> 

			
			Select Data Between Dates <asp:CheckBox ID="CheckBox1" runat="server" oncheckedchanged="CheckBox1_CheckedChanged" AutoPostBack="true" style="font-size: small"/>
	<asp:Panel runat="server" ID="panel1"></asp:Panel>
    </div>
      <p>&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; Todays date is: 
            <asp:Label ID="lblday" runat="server"></asp:Label>
      </p>
     <p spellcheck="true">Selected date is: 
            <asp:Label ID="lblbday" runat="server"></asp:Label>
         
			&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp;&nbsp; 
				<asp:Label ID="lblbday2" runat="server"></asp:Label>				

		 <p> Select Time&nbsp;&nbsp;&nbsp;&nbsp;
	<asp:DropDownList id="DropDownList1" runat="server" onselectedindexchanged="setTime1">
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
<asp:DropDownList id="DropDownList2" runat="server" onselectedindexchanged="setTime2">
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


    	 	&nbsp;</p>


    	
		<h3> Select First Date:</h3>
		<asp:Calendar ID="Calendar1" runat="server"  SelectionMode="DayWeekMonth" onselectionchanged="Calendar1_SelectionChanged" BackColor="White" BorderColor="White" BorderWidth="1px" Font-Names="Verdana" Font-Size="9pt" ForeColor="Black" Height="190px" NextPrevFormat="FullMonth" Width="350px"> 
    		<DayHeaderStyle Font-Bold="True" Font-Size="8pt" />
			<NextPrevStyle Font-Bold="True" Font-Size="8pt" ForeColor="#333333" VerticalAlign="Bottom" />
			<OtherMonthDayStyle ForeColor="#999999" />
			<SelectedDayStyle BackColor="#333399" ForeColor="White" />
			<TitleStyle BackColor="White" BorderColor="Black" BorderWidth="4px" Font-Bold="True" Font-Size="12pt" ForeColor="#333399" />
			<TodayDayStyle BackColor="#CCCCCC" />		
    </asp:Calendar>
</div>
<div id="date2" style="position: relative; left: 500px; margin-top: -248px;">
          <h4><%=secondDate%></h4>
	<asp:Calendar ID="Calendar2" runat="server" BackColor="White" BorderColor="White" BorderWidth="1px" Font-Names="Verdana" Font-Size="9pt" ForeColor="Black" Height="190px" NextPrevFormat="FullMonth" onselectionchanged="Calendar2_SelectionChanged" SelectionMode="DayWeekMonth" Width="350px">
			<DayHeaderStyle Font-Bold="True" Font-Size="8pt" />
			<NextPrevStyle Font-Bold="True" Font-Size="8pt" ForeColor="#333333" VerticalAlign="Bottom" />
			<OtherMonthDayStyle ForeColor="#999999" />
			<SelectedDayStyle BackColor="#333399" ForeColor="White" />
			<TitleStyle BackColor="White" BorderColor="Black" BorderWidth="4px" Font-Bold="True" Font-Size="12pt" ForeColor="#333399" />
			<TodayDayStyle BackColor="#CCCCCC" />
			</asp:Calendar>
		</h3>
		
</div>	
			
		 	</ContentTemplate></asp:UpdatePanel>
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

<asp:Content ID="Content2" runat="server" contentplaceholderid="HeadContent">
	<style type="text/css">
		.auto-style1 {
			font-size: large;
		}
		#date1 {
			font-size: small;
		}
	</style>
</asp:Content>


