// SupplyChain/CreatePurchaseOrder: add and remove line items. Loads after search-pick.js.
const linesBody = document.getElementById('linesBody');
const firstRow = linesBody.querySelector('.line-row');
const blankRow = firstRow.cloneNode(true);
let lines = 1;

// Every row has a search box of its own, whose list needs an id of its own.
const nameParts = (row, number) => {
    const input = row.querySelector('[role="combobox"]');
    input.id = `ItemSearch${number}`;
    input.setAttribute('aria-label', `Item ${number}`);
    input.setAttribute('aria-controls', `ItemSearchList${number}`);
    row.querySelector('[role="listbox"]').id = `ItemSearchList${number}`;
};
nameParts(firstRow, lines);

document.getElementById('addLineBtn').addEventListener('click', () => {
    const row = blankRow.cloneNode(true);
    nameParts(row, ++lines);
    linesBody.append(row);
    startSearchPick(row.querySelector('[data-search-pick]'));
});

linesBody.addEventListener('click', e => {
    if (e.target.closest('.remove-line')) e.target.closest('tr').remove();
});

// Choosing an item fills in its usual cost.
linesBody.addEventListener('change', e => {
    if (e.target.name !== 'ItemIds') return;
    const { cost } = JSON.parse(e.target.dataset.choice);
    if (cost !== undefined) e.target.closest('tr').querySelector('input[name="UnitCosts"]').value = cost;
});
