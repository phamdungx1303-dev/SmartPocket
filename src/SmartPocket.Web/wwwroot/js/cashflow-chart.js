(() => {
    const canvas = document.getElementById('cashflow-bar-chart');
    if (!canvas || typeof Chart === 'undefined') {
        return;
    }

    const rows = Array.from(document.querySelectorAll('.cashflow-table tbody tr[data-month]'));
    if (rows.length === 0) {
        return;
    }

    const labels = rows.map(row => row.dataset.month);
    const incomeValues = rows.map(row => Number(row.dataset.incomeValue) || 0);
    const expenseValues = rows.map(row => Number(row.dataset.expenseValue) || 0);
    const formatters = new Map();

    const getFormatter = decimals => {
        if (!formatters.has(decimals)) {
            formatters.set(decimals, new Intl.NumberFormat('vi-VN', { maximumFractionDigits: decimals }));
        }

        return formatters.get(decimals);
    };

    const getMinTickStep = (ticks, fallbackValue) => {
        let minStep = Number.POSITIVE_INFINITY;
        if (Array.isArray(ticks)) {
            for (let i = 1; i < ticks.length; i++) {
                const prev = Number(ticks[i - 1].value);
                const curr = Number(ticks[i].value);
                const step = Math.abs(curr - prev);
                if (Number.isFinite(step) && step > 0 && step < minStep) {
                    minStep = step;
                }
            }
        }

        if (!Number.isFinite(minStep)) {
            const absFallback = Math.abs(fallbackValue);
            return absFallback > 0 ? absFallback : 1;
        }

        return minStep;
    };

    const formatTick = (value, _index, ticks) => {
        const numeric = Number(value);
        if (!Number.isFinite(numeric)) {
            return '';
        }

        if (numeric === 0) {
            return '0 ₫';
        }

        if (Math.abs(numeric) >= 1e15) {
            return `${numeric.toExponential(1)} ₫`;
        }

        const minStep = getMinTickStep(ticks, numeric);
        if (minStep < 1e-6) {
            return `${numeric.toExponential(2)} ₫`;
        }

        const decimals = minStep < 1
            ? Math.min(20, Math.max(2, Math.ceil(-Math.log10(minStep)) + 1))
            : 2;
        const cleaned = Number(numeric.toFixed(decimals));
        return `${getFormatter(decimals).format(cleaned)} ₫`;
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
