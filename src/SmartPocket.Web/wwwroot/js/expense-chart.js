const canvas = document.getElementById('expense-pie');
const legend = Array.from(document.querySelectorAll('.chart-legend li'));
const names = legend.map(row => row.querySelector('.chart-name').textContent);

// Only the chart geometry uses numbers. All displayed amounts come from the server.
new Chart(canvas, {
    type: 'pie',
    data: {
        labels: names,
        datasets: [{
            data: legend.map(row => Number(row.dataset.weight)),
            backgroundColor: legend.map(row => row.dataset.color),
            borderColor: '#fff',
            borderWidth: 2
        }]
    },
    options: {
        responsive: true,
        maintainAspectRatio: false,
        animation: false,
        plugins: {
            legend: { display: false },
            tooltip: {
                callbacks: {
                    label({ dataIndex }) {
                        const row = legend[dataIndex];
                        return row.querySelector('.chart-amount').textContent +
                            ' · ' + row.querySelector('.chart-share').textContent;
                    }
                }
            }
        }
    }
});
