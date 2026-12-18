(() => {
    const parseNumber = value => {
        const number = Number.parseFloat(value.replace(',', '.'));
        return Number.isFinite(number) && number >= 0 ? number : null;
    };

    const formatMacro = value => String(Math.round((value + Number.EPSILON) * 10) / 10);
    const macroCalories = [4, 9, 4];

    document.querySelectorAll('[data-meal-item-editor]').forEach(editor => {
        const calorieInput = editor.querySelector('.js-meal-calories');
        const macroInputs = Array.from(editor.querySelectorAll('.js-meal-macro'));
        if (!calorieInput || macroInputs.length !== 3) return;

        let baseCalories = null;
        let baseMacros = [];

        const captureBaseline = () => {
            baseCalories = parseNumber(calorieInput.value);
            baseMacros = macroInputs.map(input => parseNumber(input.value));
        };

        calorieInput.addEventListener('focus', captureBaseline);
        macroInputs.forEach(input => input.addEventListener('focus', captureBaseline));

        calorieInput.addEventListener('input', () => {
            const calories = parseNumber(calorieInput.value);
            if (calories === null || baseCalories === null || baseCalories <= 0 || baseMacros.some(value => value === null)) return;

            const ratio = calories / baseCalories;
            macroInputs.forEach((input, index) => {
                input.value = formatMacro(baseMacros[index] * ratio);
            });
        });

        macroInputs.forEach(input => input.addEventListener('input', () => {
            const macros = macroInputs.map(macroInput => parseNumber(macroInput.value));
            if (baseCalories === null || baseMacros.some(value => value === null) || macros.some(value => value === null)) return;

            const calorieDifference = macros.reduce(
                (total, value, index) => total + (value - baseMacros[index]) * macroCalories[index],
                0);
            calorieInput.value = String(Math.max(0, Math.round(baseCalories + calorieDifference)));
        }));

        captureBaseline();
    });
})();
