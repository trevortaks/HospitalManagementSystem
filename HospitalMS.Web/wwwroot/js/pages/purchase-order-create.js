// SupplyChain/CreatePurchaseOrder: add and remove line items.
const linesBody = document.getElementById('linesBody');
const blankRow = linesBody.querySelector('.line-row').cloneNode(true);

document.getElementById('addLineBtn').addEventListener('click', () => linesBody.appendChild(blankRow.cloneNode(true)));

linesBody.addEventListener('click', e => {
    if (e.target.closest('.remove-line')) e.target.closest('tr').remove();
});

// Choosing an item fills in its usual cost.
linesBody.addEventListener('change', e => {
    if (!e.target.matches('select')) return;
    const cost = e.target.selectedOptions[0]?.dataset.cost;
    if (cost) e.target.closest('tr').querySelector('input[name="UnitCosts"]').value = cost;
});
