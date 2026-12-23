// 商品編輯頁：分類、圖片、規格分類與 SKU 的增減。
// 欄位名稱裡的索引（SpecGroups[0]、Skus[0]）在每次增減後由 renumber() 照畫面順序重編
(function () {
    'use strict';

    var form = document.getElementById('productForm');

    function button(className, icon, title, onClick) {
        var node = document.createElement('button');
        node.type = 'button';
        node.className = className;
        node.title = title;
        node.setAttribute('aria-label', title);
        node.innerHTML = '<i class="fa-solid ' + icon + '" aria-hidden="true"></i>';
        node.addEventListener('click', onClick);
        return node;
    }

    function hidden(name, value) {
        var node = document.createElement('input');
        node.type = 'hidden';
        node.name = name;
        node.value = value;
        return node;
    }

    // 在單行欄位按 Enter 不送出整張表單，免得還沒填完就存檔
    form.addEventListener('keydown', function (e) {
        if (e.key === 'Enter' && e.target.matches('input')) e.preventDefault();
    });

    // ---------- 品牌 ----------
    var brand = document.getElementById('BrandId');

    function showSupplier() {
        var name = brand.selectedOptions.length ? brand.selectedOptions[0].dataset.supplier : '';
        document.getElementById('supplierName').textContent = brand.value ? '供應商：' + (name || '未設定') : '';
    }
    tHerd.searchSelect(brand).on('change', showSupplier);
    showSupplier();

    // ---------- 分類 ----------
    var typeList = document.getElementById('productTypes');
    var types = JSON.parse(typeList.dataset.types);

    function renderTypes() {
        typeList.replaceChildren.apply(typeList, types.map(function (type, i) {
            var row = document.createElement('div');
            row.className = 'type-row';

            var check = document.createElement('div');
            check.className = 'form-check';
            var radio = document.createElement('input');
            radio.type = 'radio';
            radio.className = 'form-check-input';
            radio.name = 'primaryType';
            radio.id = 'primaryType' + i;
            radio.checked = type.isPrimary;
            radio.addEventListener('change', function () {
                types.forEach(function (other) { other.isPrimary = other === type; });
                renderTypes();
            });
            var label = document.createElement('label');
            label.className = 'form-check-label';
            label.htmlFor = radio.id;
            label.textContent = type.label || '編號 ' + type.productTypeId;
            check.append(radio, label);

            row.append(check);
            if (type.isPrimary) {
                var badge = document.createElement('span');
                badge.className = 'badge badge-tag';
                badge.textContent = '主分類';
                row.append(badge);
            }
            row.append(
                button('btn btn-sm btn-outline-danger', 'fa-xmark', '移除分類', function () {
                    types.splice(i, 1);
                    if (type.isPrimary && types.length) types[0].isPrimary = true;
                    renderTypes();
                }),
                hidden('Types[' + i + '].ProductTypeId', type.productTypeId),
                hidden('Types[' + i + '].IsPrimary', type.isPrimary));
            return row;
        }));
    }

    var typePicker = tHerd.searchSelect(document.getElementById('typePicker'), { placeholder: '加入分類' });
    typePicker.on('select2:select', function (e) {
        var id = Number(e.params.data.id);
        if (!types.some(function (type) { return type.productTypeId === id; })) {
            types.push({ productTypeId: id, label: e.params.data.text, isPrimary: types.length === 0 });
            renderTypes();
        }
        typePicker.val(null).trigger('change');
    });
    renderTypes();

    // ---------- 圖片 ----------
    var imageGrid = document.getElementById('productImages');
    var images = JSON.parse(imageGrid.dataset.images);

    function moveImage(from, to) {
        images.splice(to, 0, images.splice(from, 1)[0]);
        renderImages();
    }

    function renderImages() {
        if (images.length === 0) {
            var empty = document.createElement('div');
            empty.className = 'image-empty';
            empty.textContent = '還沒有圖片';
            imageGrid.replaceChildren(empty);
            return;
        }

        imageGrid.replaceChildren.apply(imageGrid, images.map(function (file, i) {
            var tile = document.createElement('div');
            tile.className = 'image-tile';

            var thumb = tHerd.images.thumb(file);
            if (i === 0) {
                var badge = document.createElement('span');
                badge.className = 'badge badge-tag';
                badge.textContent = '主圖';
                thumb.append(badge);
            }
            var name = document.createElement('span');
            name.className = 'image-name';
            name.textContent = name.title = tHerd.images.nameOf(file);

            var plain = 'btn btn-sm btn-outline-secondary';
            var star = button(plain, 'fa-star', '設為主圖', function () { moveImage(i, 0); });
            var left = button(plain, 'fa-arrow-left', '往前移', function () { moveImage(i, i - 1); });
            var right = button(plain, 'fa-arrow-right', '往後移', function () { moveImage(i, i + 1); });
            star.disabled = left.disabled = i === 0;
            right.disabled = i === images.length - 1;

            var actions = document.createElement('div');
            actions.className = 'image-tile-actions';
            actions.append(star, left, right,
                button(plain, 'fa-pen', '編輯圖片資訊', function () {
                    tHerd.images.edit(file.fileId).then(function (updated) {
                        if (!updated) return;
                        file.altText = updated.altText;
                        renderImages();
                    });
                }),
                button('btn btn-sm btn-outline-danger', 'fa-xmark', '從商品移除（檔案仍保留在圖庫）', function () {
                    images.splice(i, 1);
                    renderImages();
                }));

            tile.append(thumb, name, actions, hidden('ImageIds[' + i + ']', file.fileId));
            return tile;
        }));
    }

    document.getElementById('addImages').addEventListener('click', function () {
        tHerd.images.pick({
            moduleId: 'PROD',
            progId: 'Products',
            excludeIds: images.map(function (file) { return file.fileId; })
        }).then(function (files) {
            if (!files.length) return;
            images = images.concat(files);
            renderImages();
        });
    });
    renderImages();

    // ---------- 規格分類與 SKU ----------
    var groupList = document.getElementById('specGroups');
    var skuList = document.getElementById('skuList');

    function groups() { return Array.from(groupList.children); }
    function skus() { return Array.from(skuList.children); }
    function specValues(card) { return Array.from(card.querySelectorAll('[data-spec-value]')); }
    function fromTemplate(id) {
        var node = document.getElementById(id).content.firstElementChild.cloneNode(true);
        tHerd.help(node);
        return node;
    }
    function field(card, name) { return card.querySelector('[name$=".' + name + '"]'); }
    function groupName(group) { return group.querySelector('[name$=".GroupName"]').value.trim(); }

    function rename(input, scope, name) {
        var label = input.id && scope.querySelector('label[for="' + input.id + '"]');
        input.name = name;
        input.id = name.replace(/[^\w-]/g, '_');
        if (label) label.htmlFor = input.id;
    }

    function setIndex(item, prefix, i) {
        item.querySelectorAll('[name^="' + prefix + '["]').forEach(function (input) {
            rename(input, item, prefix + '[' + i + ']' + input.name.slice(input.name.indexOf(']') + 1));
        });
    }

    function renumber() {
        groups().forEach(function (group, j) { setIndex(group, 'SpecGroups', j); });
        skus().forEach(function (card, i) {
            setIndex(card, 'Skus', i);
            specValues(card).forEach(function (item, j) {
                rename(item.querySelector('input'), item, 'Skus[' + i + '].SpecValues[' + j + ']');
                item.querySelector('label').textContent = groupName(groups()[j]) || '（分類還沒命名）';
            });

            var body = card.querySelector('.sku-body');
            var toggle = card.querySelector('.sku-toggle');
            body.id = 'skuBody' + i;
            toggle.dataset.bsTarget = '#' + body.id;
            toggle.setAttribute('aria-controls', body.id);
            summarize(card, i);
        });
        updateToggleAll();
    }

    // 收合時看得到的摘要：規格、售價、庫存、是否停用
    function summarize(card, i) {
        var names = specValues(card).map(function (item) { return item.querySelector('input').value.trim(); }).filter(Boolean);
        card.querySelector('[data-title]').textContent = (i + 1) + '. ' + (names.join('／') || field(card, 'SpecCode').value.trim() || '（還沒填規格）');

        var price = Number(field(card, 'SalePrice').value) || Number(field(card, 'UnitPrice').value);
        var parts = [];
        if (price) parts.push('$' + price.toLocaleString());
        parts.push('庫存 ' + card.querySelector('[data-stock]').textContent.trim());
        var summary = card.querySelector('[data-summary]');
        summary.textContent = parts.join('　');
        if (!field(card, 'IsActive').checked) {
            var badge = document.createElement('span');
            badge.className = 'badge bg-secondary';
            badge.textContent = '停用';
            summary.append(badge);
        }
    }

    function addSpecValue(card) {
        card.querySelector('[data-spec-values]').append(fromTemplate('specValueTemplate'));
    }

    function addSku(source) {
        var card = fromTemplate('skuTemplate');
        groups().forEach(function () { addSpecValue(card); });

        if (source) {
            // 編號與條碼每個 SKU 不同，不複製
            source.querySelectorAll('input[name^="Skus["]').forEach(function (input) {
                var name = input.name.slice(input.name.indexOf('.') + 1);
                if (name === 'SkuId' || name === 'Barcode' || name.indexOf('SpecValues') === 0) return;
                var target = field(card, name);
                target.value = input.value;
                target.checked = input.checked;
            });
            specValues(source).forEach(function (item, j) {
                specValues(card)[j].querySelector('input').value = item.querySelector('input').value;
            });
        }

        skuList.append(card);
        renumber();
        card.scrollIntoView({ behavior: 'smooth', block: 'start' });
        card.querySelector('.sku-body input:not([type="hidden"])').focus({ preventScroll: true });
    }

    document.querySelectorAll('[data-add-sku]').forEach(function (node) {
        node.addEventListener('click', function () { addSku(null); });
    });

    skuList.addEventListener('click', function (e) {
        var card = e.target.closest('[data-sku]');
        if (!card) return;
        if (e.target.closest('[data-copy]')) addSku(card);
        if (e.target.closest('[data-remove]')) {
            card.remove();
            renumber();
        }
    });
    skuList.addEventListener('input', function (e) {
        var card = e.target.closest('[data-sku]');
        summarize(card, skus().indexOf(card));
    });

    // 全部展開／收合
    var toggleAll = document.getElementById('toggleSkus');

    function anyCollapsed() { return !!skuList.querySelector('.sku-body:not(.show)'); }
    function updateToggleAll() {
        toggleAll.textContent = anyCollapsed() ? '全部展開' : '全部收合';
        toggleAll.classList.toggle('d-none', skus().length < 2);
    }
    toggleAll.addEventListener('click', function () {
        var open = anyCollapsed();
        skuList.querySelectorAll('.sku-body').forEach(function (body) {
            bootstrap.Collapse.getOrCreateInstance(body, { toggle: false })[open ? 'show' : 'hide']();
        });
    });
    ['shown.bs.collapse', 'hidden.bs.collapse'].forEach(function (type) { skuList.addEventListener(type, updateToggleAll); });

    // 規格分類改名、增減、調整順序時，每個 SKU 的規格值欄位跟著變
    document.getElementById('addSpecGroup').addEventListener('click', function () {
        var group = fromTemplate('specGroupTemplate');
        groupList.append(group);
        skus().forEach(addSpecValue);
        renumber();
        group.querySelector('[name$=".GroupName"]').focus();
    });

    groupList.addEventListener('input', function () { renumber(); });

    groupList.addEventListener('click', function (e) {
        var group = e.target.closest('[data-spec-group]');
        if (!group) return;
        var j = groups().indexOf(group);

        if (e.target.closest('[data-move]') && j > 0) {
            groupList.insertBefore(group, groups()[j - 1]);
            skus().forEach(function (card) {
                var items = specValues(card);
                items[j].parentElement.insertBefore(items[j], items[j - 1]);
            });
            renumber();
        }

        if (e.target.closest('[data-remove]')) {
            var filled = skus().some(function (card) { return specValues(card)[j].querySelector('input').value.trim(); });
            var ask = filled
                ? tHerd.confirm({
                    title: '移除「' + (groupName(group) || '這個分類') + '」？',
                    text: '每個 SKU 在這個分類填的值會一起移除，存檔後生效。',
                    confirmText: '移除',
                    danger: true
                })
                : Promise.resolve(true);
            ask.then(function (ok) {
                if (!ok) return;
                group.remove();
                skus().forEach(function (card) { specValues(card)[j].remove(); });
                renumber();
            });
        }
    });

    renumber();

    // ---------- 開發環境的測試資料 ----------
    var fillSample = document.getElementById('fillSample');
    if (fillSample) {
        fillSample.addEventListener('click', function () {
            var stamp = new Date().toISOString().replace(/\D/g, '').slice(2, 14);
            var today = new Date().toLocaleDateString('sv-SE');
            var values = {
                ProductName: '測試商品 ' + stamp, Weight: 500, VolumeCubicMeter: 100,
                ShortDesc: '測試用的商品簡述', FullDesc: '測試用的商品說明'
            };
            Object.keys(values).forEach(function (name) { document.getElementById(name).value = values[name]; });
            brand.selectedIndex = 1;
            $(brand).trigger('change');
            if (!types.length) {
                var first = document.getElementById('typePicker').options[1];
                types.push({ productTypeId: Number(first.value), label: first.text, isPrimary: true });
                renderTypes();
            }

            var sku = {
                SpecCode: 'T1', CostPrice: 100, ListPrice: 300, UnitPrice: 250, SalePrice: 200,
                SafetyStockQty: 10, ReorderPoint: 20, MaxStockQty: 100, ShelfLifeDays: 365, StartDate: today
            };
            skus().forEach(function (card) {
                Object.keys(sku).forEach(function (name) { field(card, name).value = sku[name]; });
                specValues(card).forEach(function (item, j) { item.querySelector('input').value = '測試值 ' + (j + 1); });
            });
            renumber();
        });
    }
})();
