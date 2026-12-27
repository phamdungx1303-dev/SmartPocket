(() => {
    const canvas = document.getElementById('cashflow-bar-chart');
    if (!canvas || typeof Chart === 'undefined') {
        return;
    }

    const rows = Array.from(document.querySelectorAll('.cashflow-table tbody tr[data-month]'));
    if (rows.length === 0) {
        return;
    }

    const viFormatter = new Intl.NumberFormat('vi-VN', { maximumFractionDigits: 2 });
    const labels = rows.map(row => row.dataset.month);
    const incomeValues = rows.map(row => Number(row.dataset.incomeValue) || 0);
    const expenseValues = rows.map(row => Number(row.dataset.expenseValue) || 0);

    const formatTick = value => {
        const numeric = Number(value);
        if (!Number.isFinite(numeric)) {
            return '';
        }

        if (Math.abs(numeric) >= 1e15) {
            return `${numeric.toExponential(1)} ₫`;
        }

        return `${viFormatter.format(numeric)} ₫`;
    };

    new Chart(canvas, {
        type: 'bar',
        data: {
            labels,
            datasets: [
                {
                    label: 'Thu nhập',
                    data: incomeValues,
                    backgroundColor: '#08734d',
                    borderRadius: 4,
                    maxBarThickness: 36
                },
                {
                    label: 'Chi tiêu',
                    data: expenseValues,
                    backgroundColor: '#b42337',
                    borderRadius: 4,
                    maxBarThickness: 36
                }
            ]
        },
        options: {
            responsive: true,
            maintainAspectRatio: false,
            animation: false,
            interaction: {
                mode: 'index',
                intersect: false
            },
            scales: {
                x: {
                    grid: {
                        display: false
                    }
                },
                y: {
                    beginAtZero: true,
                    ticks: {
                        callback: formatTick
                    }
                }
            },
            plugins: {
                legend: {
                    display: false
                },
                tooltip: {
                    callbacks: {
                        label(context) {
                            const row = rows[context.dataIndex];
                            const exactLabel = context.datasetIndex === 0
                                ? row.dataset.incomeLabel
                                : row.dataset.expenseLabel;
                            return `${context.dataset.label}: ${exactLabel}`;
                        }
                    }
                }
            }
        }
    });
})();
