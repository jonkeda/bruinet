// Cut from target/src/Eshop.Web/Components/Forms/Validation.js (task 12.24), whole: the validators' script.
// The validators of a page's form: the app's own script, written into the page by ValidationScript, with no address of
// its own and no handler in an attribute of the form or its button (D-023, TGT.R10); the old WebUIValidation.js is not
// used. Each message's span names its field and its rule in data-val-* (ValidatorMessage), as the server checks them
// (Validator.cs). When the old script checked, this one checks (D-023 point 1, D-031):
// - a field, when it is left with a value other than the one it had when it was entered (the browser's change event);
// - a field, on Enter in it, which then does not send the form while the field fails;
// - every field, when the form is sent, which is then not sent while one fails.
// Nothing is checked when a field is left unchanged. A message shows while its field fails, and hides once it passes.
(function () {
    'use strict';

    // The value without white space before and after it, as the old ValidatorTrim.
    function trimmed(value) {
        var match = value.match(/^\s*(\S+(\s+\S+)*)\s*$/);
        return match === null ? '' : match[1];
    }

    function escaped(text) {
        return text.replace(/[\\^$.*+?()[\]{}|-]/g, '\\$&');
    }

    // The value as a number of the rule's kind, as the old ValidatorConvert read it; null when it is not one.
    function number(value, rule) {
        if (rule.valKind === 'integer') {
            return /^\s*[-+]?\d+\s*$/.test(value) ? parseInt(value, 10) : null;
        }

        // A kind the server does not write (Validator.cs refuses it) is not read as an amount.
        if (rule.valKind !== 'currency') {
            throw new Error('The validator of ' + rule.valControltovalidate + ' is of the kind ' + rule.valKind + ', which this script does not check.');
        }

        var size = rule.valGroupsize;
        var amount = value.match(new RegExp('^\\s*([-+])?((\\d{1,' + size + '}(' + escaped(rule.valGroupchar) + '\\d{' + size + '})+)|\\d*)'
            + escaped(rule.valDecimalchar) + '?(\\d{0,' + rule.valDigits + '})\\s*$'));
        if (amount === null || (amount[2].length === 0 && amount[5].length === 0)) {
            return null;
        }

        return parseFloat((amount[1] || '') + amount[2].split(rule.valGroupchar).join('') + (amount[5].length > 0 ? '.' + amount[5] : ''));
    }

    // Whether a value passes the rule of a message's span: a required field is not empty; a range lets an empty value
    // through, and takes a number of its kind between its bounds.
    function passes(value, rule) {
        if (rule.valKind === 'required') {
            return trimmed(value) !== '';
        }

        if (trimmed(value) === '') {
            return true;
        }

        var found = number(value, rule);
        return found !== null && found >= number(rule.valMinimumvalue, rule) && found <= number(rule.valMaximumvalue, rule);
    }

    Array.prototype.forEach.call(document.forms, function (form) {
        var messages = Array.prototype.slice.call(form.querySelectorAll('span[data-val-controltovalidate]'));
        var fields = [];

        function field(message) {
            return form.elements.namedItem(message.dataset.valControltovalidate);
        }

        // Checks each message's field, shows or hides the message, and says whether all passed.
        function check(checked) {
            var all = true;
            checked.forEach(function (message) {
                var ok = passes(field(message).value, message.dataset);
                message.style.display = ok ? 'none' : 'inline';
                all = all && ok;
            });
            return all;
        }

        messages.forEach(function (message) {
            if (fields.indexOf(field(message)) === -1) {
                fields.push(field(message));
            }
        });

        fields.forEach(function (input) {
            var own = messages.filter(function (message) {
                return field(message) === input;
            });

            input.addEventListener('change', function () {
                check(own);
            });

            input.addEventListener('keydown', function (event) {
                if (event.key === 'Enter' && !check(own)) {
                    event.preventDefault();
                }
            });
        });

        form.addEventListener('submit', function (event) {
            if (!check(messages)) {
                event.preventDefault();
            }
        });
    });
}());
