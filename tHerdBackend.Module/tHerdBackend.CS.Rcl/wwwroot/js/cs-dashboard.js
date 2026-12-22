// 儀表板：取數、畫圖、匯出。數字的算法在後端 DashboardService，這裡只負責顯示
(function () {
    'use strict';

    const root = document.getElementById('dashboard');
    const $id = id => document.getElementById(id);
    const esc = value => tHerd.escapeHtml(value ?? '');

    // ---------- 格式與配色 ----------
    const moneyFormat = new Intl.NumberFormat('zh-TW', { style: 'currency', currency: 'TWD', maximumFractionDigits: 0 });
    const countFormat = new Intl.NumberFormat('zh-TW');
    const money = value => moneyFormat.format(value);
    const count = value => countFormat.format(value);

    const css = getComputedStyle(document.documentElement);
    const cssVar = name => css.getPropertyValue(name).trim();
    const color = { revenue: cssVar('--chart-1'), orders: cssVar('--chart-2'), previous: cssVar('--chart-other') };
    Chart.defaults.font.family = getComputedStyle(document.body).fontFamily;
    Chart.defaults.color = cssVar('--admin-neutral');
    Chart.defaults.borderColor = cssVar('--grid-line');
    Chart.defaults.maintainAspectRatio = false;
    Chart.defaults.animation.duration = 300;

    // ---------- 狀態 ----------
    const field = {
        days: $id('days'), compareOn: $id('compareOn'), compareWith: $id('compareWith'),
        category: $id('category'), autoOn: $id('autoOn'), autoSeconds: $id('autoSeconds')
    };
    const data = { overview: null, sales: null, members: [], logistics: [], issues: [] };
    const choice = { dimension: 'day', logisticsMetric: 'orders' };
    const compareLabel = () => field.compareWith.value === 'yoy' ? '去年同期' : '上期';

    // ---------- 取數 ----------
    async function get(path, params) {
        const response = await fetch(`${root.dataset.api}/${path}?${new URLSearchParams(params)}`);
        if (!response.ok) throw new Error(`${path} 回應 ${response.status}`);
        return response.json();
    }

    // 連續切換條件時，只採用最後一次的結果
    let latest = 0;

    async function refresh(silent) {
        const turn = ++latest;
        const days = field.days.value;
        try {
            const [overview, sales, members, logistics, issues] = await Promise.all([
                get('overview', { days: days, compare: field.compareOn.checked ? field.compareWith.value : '' }),
                get('sales', { days: days, category: field.category.value }),
                get('members', { days: days }),
                get('logistics', { days: days }),
                get('issues', {})
            ]);
            if (turn !== latest) return;
            Object.assign(data, { overview, sales, members, logistics, issues });
            renderAll();
            $id('updated').textContent = `最後更新：${new Date().toLocaleString('zh-TW', { hour12: false })}`;
        } catch (error) {
            if (turn !== latest) return;
            console.error(error);
            $id('updated').textContent = '更新失敗，畫面上不是最新資料';
            if (!silent) tHerd.error('儀表板資料讀取失敗，請稍後再試');
        }
    }

    // 換品類只影響商品排行
    async function refreshProducts() {
        const turn = ++latest;
        try {
            const sales = await get('sales', { days: field.days.value, category: field.category.value });
            if (turn !== latest) return;
            data.sales = sales;
            renderProducts();
        } catch (error) {
            console.error(error);
            if (turn === latest) tHerd.error('商品排行讀取失敗，請稍後再試');
        }
    }

    // ---------- 圖表 ----------
    const charts = {};

    // 沒有資料時不畫空的座標軸，改顯示一行字
    function draw(id, hasData, config) {
        const canvas = $id(id);
        charts[id]?.destroy();
        delete charts[id];
        canvas.parentElement.querySelector('.chart-empty')?.remove();
        if (hasData) {
            charts[id] = new Chart(canvas, config);
        } else {
            canvas.insertAdjacentHTML('afterend', '<div class="chart-empty">這段期間沒有資料</div>');
        }
    }

    // 逐日資料依日、週（星期一起算）、月加總
    function group(labels, values) {
        const sums = new Map();
        labels.forEach((label, i) => {
            const key = groupKey(label);
            sums.set(key, (sums.get(key) ?? 0) + values[i]);
        });
        return [...sums.values()];
    }

    function groupKey(label) {
        if (choice.dimension === 'day') return label;
        if (choice.dimension === 'month') return label.slice(0, 7);
        const [year, month, day] = label.split('-').map(Number);
        const date = new Date(Date.UTC(year, month - 1, day));
        date.setUTCDate(day - (date.getUTCDay() + 6) % 7);
        return date.toISOString().slice(0, 10);
    }

    function groupLabels(labels) {
        return [...new Set(labels.map(groupKey))].map(key => {
            if (choice.dimension === 'month') return key.replace('-', '/');
            const text = key.slice(5).replace('-', '/');
            return choice.dimension === 'week' ? `${text} 起` : text;
        });
    }

    function drawTrend(id, type, name, format, current, previous, stroke) {
        const labels = data.overview.labels;
        const datasets = [{
            label: name, data: group(labels, current),
            borderColor: stroke, backgroundColor: type === 'line' ? stroke + '1f' : stroke,
            borderWidth: type === 'line' ? 2 : 0, borderRadius: 3, maxBarThickness: 24,
            fill: true, cubicInterpolationMode: 'monotone', pointRadius: 0, pointHoverRadius: 5, pointHitRadius: 12, pointBackgroundColor: stroke
        }];
        if (previous) {
            datasets.push({
                type: 'line', label: compareLabel(), data: group(labels, previous),
                borderColor: color.previous, backgroundColor: color.previous, borderWidth: 2, borderDash: [6, 4],
                fill: false, cubicInterpolationMode: 'monotone', pointRadius: 0, pointHoverRadius: 5, pointHitRadius: 12
            });
        }
        const hasData = current.some(Boolean) || !!previous?.some(Boolean);
        draw(id, hasData, {
            type: type,
            data: { labels: groupLabels(labels), datasets: datasets },
            options: {
                interaction: { mode: 'index', intersect: false },
                plugins: {
                    legend: { display: !!previous, position: 'top', align: 'end', labels: { boxWidth: 12, boxHeight: 2 } },
                    tooltip: { callbacks: { label: item => `${item.dataset.label}：${format(item.parsed.y)}` } }
                },
                scales: {
                    x: { grid: { display: false }, ticks: { maxRotation: 0, autoSkipPadding: 16 } },
                    // 兩張圖的刻度留一樣寬，日期才會上下對齊
                    y: { beginAtZero: true, afterFit: axis => { axis.width = 76; }, ticks: { precision: 0, maxTicksLimit: type === 'line' ? 7 : 4, callback: format } }
                }
            }
        });
    }

    function drawRanking(id, rows, format, details) {
        draw(id, rows.some(row => row.value), {
            type: 'bar',
            data: {
                labels: rows.map(row => row.name),
                datasets: [{ data: rows.map(row => row.value), backgroundColor: rows.map(row => row.isRest ? color.previous : color.revenue), borderRadius: 4, maxBarThickness: 24 }]
            },
            options: {
                indexAxis: 'y',
                plugins: {
                    legend: { display: false },
                    tooltip: { callbacks: { label: item => details ? details(rows[item.dataIndex]) : format(item.parsed.x) } }
                },
                scales: {
                    x: { beginAtZero: true, ticks: { precision: 0, maxTicksLimit: 6, maxRotation: 0, callback: format } },
                    y: { grid: { display: false } }
                }
            }
        });
    }

    // ---------- 顯示 ----------
    const kpiFormat = { revenue: money, orders: count, units: count, averageOrder: money };

    function renderKpis() {
        const { kpi, previousKpi } = data.overview;
        Object.entries(kpiFormat).forEach(([name, format]) => {
            root.querySelector(`[data-kpi="${name}"]`).textContent = format(kpi[name]);
            root.querySelector(`[data-kpi-note="${name}"]`).textContent =
                previousKpi ? compareText(kpi[name], previousKpi[name], format) : '';
        });
    }

    function compareText(current, previous, format) {
        const base = `${compareLabel()} ${format(previous)}`;
        if (!previous || current === previous) return base;
        const percent = (current - previous) / previous * 100;
        return `${percent > 0 ? '▲' : '▼'} ${Math.abs(percent).toFixed(1)}%　${base}`;
    }

    function renderTrend() {
        const o = data.overview;
        drawTrend('revenueChart', 'line', '營收', money, o.revenue, o.previousRevenue, color.revenue);
        drawTrend('ordersChart', 'bar', '訂單數', count, o.orders, o.previousOrders, color.orders);
    }

    function renderProducts() {
        const products = data.sales.products;
        $id('topProducts').innerHTML = products.length
            ? products.map(p => `
                <tr>
                    <td class="text-center">${p.rank}</td>
                    <td>${esc(p.productName)}<div class="small text-muted">${esc(p.productCode)}　${esc(p.categoryName)}</div></td>
                    <td class="text-end">${count(p.qty)}</td>
                    <td class="text-end">${money(p.amount)}</td>
                    <td class="text-end">${p.share.toFixed(1)}%</td>
                </tr>`).join('')
            : '<tr><td colspan="5" class="text-center text-muted py-5">這段期間沒有銷售</td></tr>';
    }

    // 選項只列這段期間有賣出的品類；目前選的品類就算沒賣出也留著
    function renderCategoryOptions() {
        const selected = field.category.selectedOptions[0];
        const options = data.sales.categories.map(c => ({ code: c.code, name: c.name }));
        if (selected.value && !options.some(o => o.code === selected.value))
            options.push({ code: selected.value, name: selected.text });
        field.category.innerHTML = '<option value="">全部品類</option>'
            + options.map(o => `<option value="${esc(o.code)}">${esc(o.name)}</option>`).join('');
        field.category.value = selected.value;
    }

    // 品類很多，圖上只列前 10 名，其餘合併成一條
    function topCategories() {
        const rows = data.sales.categories.map(c => ({ name: c.name, value: c.amount }));
        const rest = rows.splice(10);
        if (rest.length)
            rows.push({ name: `其他 ${rest.length} 類`, value: rest.reduce((sum, row) => sum + row.value, 0), isRest: true });
        return rows;
    }

    function renderLogistics() {
        const metric = choice.logisticsMetric;
        drawRanking('logisticsChart', data.logistics.map(l => ({ name: l.name, value: l[metric] })),
            metric === 'orders' ? count : money);
    }

    function renderIssues() {
        const issues = data.issues;
        $id('issueCount').textContent = issues.length ? `（${issues.length}）` : '';
        $id('btnIssues').classList.toggle('btn-outline-danger', issues.length > 0);
        $id('btnIssues').classList.toggle('btn-outline-secondary', issues.length === 0);
        $id('issueList').innerHTML = issues.length
            ? issues.map(text => `<li class="mb-2">${esc(text)}</li>`).join('')
            : '<li>目前沒有異常</li>';
    }

    function renderAll() {
        renderKpis();
        renderTrend();
        renderCategoryOptions();
        renderProducts();
        drawRanking('categoryChart', topCategories(), money);
        drawRanking('memberChart', data.members.map(m => ({ name: String(m.userNumberId), value: m.total, member: m })), money,
            row => [`消費總額 ${money(row.value)}`, `訂單 ${count(row.member.orders)} 筆`, `平均 ${money(row.member.average)}`]);
        renderLogistics();
        renderIssues();
    }

    // ---------- 條件 ----------
    function bindSegment(id, name, render) {
        const buttons = [...$id(id).querySelectorAll('button')];
        buttons.forEach(button => button.addEventListener('click', () => {
            choice[name] = button.dataset.value;
            buttons.forEach(b => b.classList.toggle('active', b === button));
            if (data.overview) render();
        }));
    }

    bindSegment('dimension', 'dimension', renderTrend);
    bindSegment('logisticsMetric', 'logisticsMetric', renderLogistics);

    field.days.addEventListener('change', () => refresh());
    field.category.addEventListener('change', refreshProducts);
    field.compareOn.addEventListener('change', () => {
        field.compareWith.disabled = !field.compareOn.checked;
        refresh();
    });
    field.compareWith.addEventListener('change', () => refresh());
    $id('btnRefresh').addEventListener('click', () => refresh());

    // 清除篩選：回到剛進頁面的條件；自動刷新不是篩選，維持原狀
    $id('btnClear').addEventListener('click', () => {
        field.days.value = '30';
        field.category.value = '';
        field.compareOn.checked = false;
        field.compareWith.value = 'last';
        field.compareWith.disabled = true;
        choice.dimension = 'day';
        $id('dimension').querySelectorAll('button').forEach(b => b.classList.toggle('active', b.dataset.value === 'day'));
        refresh();
    });

    let timer = null;
    function scheduleRefresh() {
        clearInterval(timer);
        field.autoSeconds.disabled = !field.autoOn.checked;
        if (!field.autoOn.checked) return;
        // 分頁在背景時不取數
        timer = setInterval(() => { if (!document.hidden) refresh(true); }, Number(field.autoSeconds.value) * 1000);
    }
    field.autoOn.addEventListener('change', scheduleRefresh);
    field.autoSeconds.addEventListener('change', scheduleRefresh);

    // ---------- 放大 ----------
    function toggleZoom(card, on) {
        card.classList.toggle('chart-zoomed', on);
        const button = card.querySelector('.js-zoom');
        button.setAttribute('aria-label', on ? '還原圖表大小' : '放大圖表');
        button.querySelector('i').className = on ? 'fa-solid fa-compress' : 'fa-solid fa-expand';
        document.body.style.overflow = on ? 'hidden' : '';
    }

    root.querySelectorAll('.js-zoom').forEach(button => button.addEventListener('click', () => {
        const card = button.closest('.card');
        toggleZoom(card, !card.classList.contains('chart-zoomed'));
    }));
    document.addEventListener('keydown', e => {
        const card = root.querySelector('.chart-zoomed');
        if (e.key === 'Escape' && card) toggleZoom(card, false);
    });
    window.addEventListener('beforeprint', () => Object.values(charts).forEach(chart => chart.resize()));

    // ---------- 匯出 ----------
    function save(blob, name) {
        const link = document.createElement('a');
        link.href = URL.createObjectURL(blob);
        link.download = name;
        link.click();
        URL.revokeObjectURL(link.href);
    }

    root.querySelectorAll('[data-export-kpi]').forEach(button => button.addEventListener('click', async () => {
        try {
            const response = await fetch(`${root.dataset.export}/${button.dataset.exportKpi}?days=${field.days.value}`);
            if (!response.ok) throw new Error(`匯出回應 ${response.status}`);
            const name = /filename="?([^";]+)"?/i.exec(response.headers.get('Content-Disposition') ?? '')?.[1];
            save(await response.blob(), name ?? 'kpi');
        } catch (error) {
            console.error(error);
            tHerd.error('匯出失敗，請稍後再試');
        }
    }));

    $id('printPage').addEventListener('click', () => window.print());

    $id('btnIssues').addEventListener('click', () => bootstrap.Modal.getOrCreateInstance('#issueModal').show());

    $id('issuesCsv').addEventListener('click', () => {
        const cell = text => `"${String(text).replaceAll('"', '""')}"`;
        const rows = [['編號', '異常說明'], ...data.issues.map((text, i) => [i + 1, text])];
        // 開頭加 BOM，Excel 開啟才不會亂碼
        save(new Blob(['\uFEFF' + rows.map(row => row.map(cell).join(',')).join('\r\n')], { type: 'text/csv;charset=utf-8' }), '異常清單.csv');
    });

    $id('issuesPrint').addEventListener('click', () => {
        const page = window.open('', '_blank');
        if (!page) {
            tHerd.warn('瀏覽器擋下了新視窗，請允許彈出視窗後再試');
            return;
        }
        const rows = data.issues.length
            ? data.issues.map((text, i) => `<tr><td>${i + 1}</td><td>${esc(text)}</td></tr>`).join('')
            : '<tr><td colspan="2">目前沒有異常</td></tr>';
        page.document.write(`<!DOCTYPE html><html lang="zh-Hant"><head><meta charset="utf-8"><title>異常清單</title>
            <style>
                body { font-family: system-ui, "Microsoft JhengHei", sans-serif; margin: 24px; }
                table { width: 100%; border-collapse: collapse; margin-top: 12px; }
                th, td { border: 1px solid #ccc; padding: 8px; text-align: left; }
            </style></head><body>
            <h2>異常清單</h2>
            <div>產生時間：${new Date().toLocaleString('zh-TW', { hour12: false })}</div>
            <table><thead><tr><th>編號</th><th>異常說明</th></tr></thead><tbody>${rows}</tbody></table>
            </body></html>`);
        page.document.close();
        page.focus();
        page.print();
    });

    refresh();
})();
