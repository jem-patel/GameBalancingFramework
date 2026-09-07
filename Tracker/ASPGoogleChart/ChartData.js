// Wait for the DOM to be ready
document.addEventListener("DOMContentLoaded", function () {
    google.charts.load("current", { packages: ["corechart"] });
    google.charts.setOnLoadCallback(setChart);
});

function setChart() {
    $.ajax({
        url: "GoogleChart.aspx/GetChartData",
        type: "POST",
        contentType: "application/json; charset=utf-8",
        success: function (data) {
            chartData = data.d;
            drawChart();
        },
        error: function () {
            alert("Error loading data! Please try again.");
        }
    });
}

function graph() {
    var dtArray = chartData.map(function (data) {
        return google.visualization.arrayToDataTable(data);
    });

    if (dtArray.length === 1) {
        return dtArray[0];
    } else {
        var joinedData = dtArray.reduce(function (prev, curr) {
            return google.visualization.data.join(prev, curr, "full", [[0, 0]], [1], [1]);
        });
        return joinedData;
    }
}

function chartType(data, options) {
    var chart;
    if (<%= graphType %> === 0) {
        chart = new google.visualization.LineChart(document.getElementById("chart_div"));
    } else {
        chart = new google.visualization.ColumnChart(document.getElementById("chart_div"));
    }
    chart.draw(data, options);
}

function drawChart() {
    var data = graph();
    var draw = data.getNumberOfRows() > 0 ? 3 : 0;

    var options = {
        series: {
            0: { color: "#7eb8bf" },
        },
        title: "Data Retrieved",
        interpolateNulls: true,
        titleTextStyle: { color: "#FFF", fontName: "Arial", fontSize: 15 },
        legend: { position: "bottom", textStyle: { color: "#FFF" } },
        areaOpacity: 1.0,
        lineWidth: draw,
        pointSize: draw,
        hAxis: { title: "Time", textStyle: { color: "#FFF" }, titleTextStyle: { color: "#FFF", italic: false } },
        vAxis: { title: "Date", textStyle: { color: "#FFF" }, titleTextStyle: { color: "#FFF", italic: false } },
        animation: { duration: 1000, easing: "out", startup: true },
        colors: ["#00e5dd", "#a213d6", "#d6124d", "#fcb502"],
        backgroundColor: "#505050",
    };

    chartType(data, options);
}
