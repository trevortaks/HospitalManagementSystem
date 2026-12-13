// SupplyChain/CreatePurchaseOrder: add/remove order lines and prefill the unit cost.
// New lines are cloned from <template id="lineRowTemplate">.
(() => {
    const body = document.getElementById('linesBody');
    const template = document.getElementById('lineRowTemplate');
    if (!body || !template) return;

    document.getElementById('addLineBtn')?.addEventListener('click', () => {
        body.append(template.content.cloneNode(true));
    });

    body.addEventListener('change', e => {
        if (!e.target.matches('select[name="ItemIds"]')) return;
        const opt = e.target.selectedOptions[0];
        const costInput = e.target.closest('tr').querySelector('input[name="UnitCosts"]');
        if (opt && opt.dataset.cost) costInput.value = opt.dataset.cost;
    });

    body.addEventListener('click', e => {
        e.target.closest('.remove-line')?.closest('tr').remove();
    });
})();
