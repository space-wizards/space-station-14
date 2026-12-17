guidebook-window-title = Guidebook
guidebook-placeholder-text = Select an entry.
guidebook-placeholder-text-2 = If you're new, head over to "New? Start here!"
guidebook-filter-placeholder-text = Filter items
guidebook-toc-header = Table of Contents
guidebook-history-back = ◀
guidebook-history-back-tooltip = Back
guidebook-history-forward = ▶
guidebook-history-forward-tooltip = Forward

guidebook-parser-error = Parser Error
guidebook-error-message = Error Message

guidebook-monkey-unspin = Unspin Monkey
guidebook-monkey-disco = Disco Monkey

guidebook-nested-effect-description =
    {$chance ->
        [1] { $effect }
        *[other] Has a { NATURALPERCENT($chance, 2) } chance to { $effect }
    }{ $conditionCount ->
        [0] .
        *[other] {" "}when { $conditions }.
    }
