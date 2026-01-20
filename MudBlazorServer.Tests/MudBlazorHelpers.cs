using Microsoft.Playwright;
using System;
using System.Threading.Tasks;

namespace MudBlazorServer.Tests.End2EndTesting.Helpers
{
        /// <summary>
        /// Useful helpers for MudBlazor forms in E2E Playwright tests.
        /// It includes methods for interacting with MudTextField, MudSelect, MudDatePicker, etc.
        /// </summary
        public static class MudBlazorHelpers
        {
            /// <summary>
            /// Fill in a MudTextField for its Label (look for the label and then the associated input).
            /// </summary>
            public static async Task FillMudTextFieldAsync(IPage page, string label, string value)
            {
                // MudBlazor: el label está dentro de .mud-input-label, el input es un <input> hermano
                var input = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::input | xpath=../input");
                await input.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await input.FillAsync(value);
            }

            /// <summary>
            /// Select an option from a MudSelect by its Label.
            /// </summary>
            public static async Task SelectMudSelectAsync(IPage page, string label, string optionText)
            {
                // Click on the MudSelect button to open the dropdown
                var select = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::div[contains(@class,'mud-select')] | xpath=../div[contains(@class,'mud-select')]");
                await select.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await select.ClickAsync();

                // Wait for the popover to appear with the options
                await page.WaitForSelectorAsync(".mud-popover-open .mud-list-item", new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 3000 });

                // Click on the desired option
                await page.ClickAsync($".mud-popover-open .mud-list-item:has-text('{optionText}')");
            }

            /// <summary>
            /// Fill in a MudDataPicker by its Label.
            /// </summary>
            public static async Task FillMudDatePickerAsync(IPage page, string label, string date)
            {
                // MudDatePicker: Find associated input and fill directly (dd MMMM yyyy format)
                var input = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::input | xpath=../input");
                await input.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await input.FillAsync(date);
            }

            /// <summary>
            /// You click on a MudCheckBox by its Label.
            /// </summary>
            public static async Task ClickMudCheckBoxAsync(IPage page, string label)
            {
                // MudCheckBox: Find the input[type=checkbox] inside the span with label
                var checkbox = page.Locator($"label:has-text('{label}')").Locator("xpath=preceding-sibling::input[@type='checkbox'] | xpath=../input[@type='checkbox']");
                await checkbox.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await checkbox.ClickAsync();
            }

            /// <summary>
            /// You click on a MudButton for its text.
            /// </summary>
            public static async Task ClickMudButtonAsync(IPage page, string buttonText)
            {
                var button = page.Locator($"button.mud-button:has-text('{buttonText}')");
                await button.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await button.ClickAsync();
            }

            /// <summary>
            /// Wait for a MudDialog with a specific title to appear.
            /// </summary>
            public static async Task WaitForMudDialogAsync(IPage page, string? titleText = null)
            {
                var selector = titleText != null
                    ? $".mud-dialog .mud-dialog-title:has-text('{titleText}')"
                    : ".mud-dialog";
                await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
            }

            /// <summary>
            /// Close a MudDialog by clicking Cancel.
            /// </summary>
            public static async Task CloseMudDialogAsync(IPage page)
            {
                await ClickMudButtonAsync(page, "Cancelar");
            }

            /// <summary>
            /// Wait for a MudSnackbar to appear with a specific message.
            /// </summary>
            public static async Task<bool> WaitForMudSnackbarAsync(IPage page, string? messageText = null, int timeoutMs = 5000)
            {
                try
                {
                    var selector = messageText != null
                        ? $".mud-snackbar:has-text('{messageText}')"
                        : ".mud-snackbar";
                    await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = timeoutMs });
                    return true;
                }
                catch
                {
                    return false;
                }
            }

            /// <summary>
            /// Click a MudBlazor button when enabled.
            /// Retry until the button is enabled (no disabled attribute) or the timeout is reached.
            /// </summary>
            public static async Task ClickMudButtonWhenEnabledAsync(IPage page, string buttonText, int timeoutMs = 5000)
            {
                var button = page.Locator($"button.mud-button:has-text('{buttonText}')").First;
                await button.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = timeoutMs });

                var fin = DateTime.UtcNow.AddMilliseconds(timeoutMs);
                while (DateTime.UtcNow < fin)
                {
                    var disabled = await button.GetAttributeAsync("disabled");
                    if (disabled == null)
                    {
                        await button.ClickAsync();
                        return;
                    }
                    await Task.Delay(200);
                }
                throw new TimeoutException($"El botón '{buttonText}' no se habilitó tras {timeoutMs}ms");
            }

            /// <summary>
            /// Wait for a MudTable to load data (check that it has visible rows).
            /// </summary>
            public static async Task WaitForMudTableDataAsync(IPage page, string? tableSelector = null, int timeoutMs = 5000)
            {
                var selector = tableSelector != null
                    ? $"{tableSelector} tbody tr"
                    : ".mud-table tbody tr";
                await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = timeoutMs });
            }

            /// <summary>
            /// You click the "Edit" button on a row in MudTable that contains the specified text.
            /// </summary>
            public static async Task ClickTableEditButtonAsync(IPage page, string rowText)
            {
                var row = page.Locator($"tr:has-text('{rowText}')");
                await row.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });

                var editButton = row.Locator("button[title='Editar'], button:has-text('Editar'), button .mud-icon-root:has-text('edit')");
                await editButton.ClickAsync();
            }

            /// <summary>
            /// You click the "Delete" button on a row in MudTable that contains the specified text.
            /// </summary>
            public static async Task ClickTableDeleteButtonAsync(IPage page, string rowText)
            {
                var row = page.Locator($"tr:has-text('{rowText}')");
                await row.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });

                var deleteButton = row.Locator("button[title='Eliminar'], button:has-text('Eliminar'), button .mud-icon-root:has-text('delete')");
                await deleteButton.ClickAsync();
            }

            /// <summary>
            /// Find a row in MudTable that contains the specified text and verify that it exists.
            /// </summary>
            public static async Task<bool> TableContainsRowAsync(IPage page, string rowText)
            {
                var row = page.Locator($".mud-table tbody tr:has-text('{rowText}')");
                return await row.CountAsync() > 0;
            }

            /// <summary>
            /// Fill in a MudNumericField for its Label.
            /// </summary>
            public static async Task FillMudNumericFieldAsync(IPage page, string label, string value)
            {
                // MudNumericField behaves like MudTextField
                await FillMudTextFieldAsync(page, label, value);
            }

            /// <summary>
            /// Fill in a multiline MudTextField (textarea) by its Label.
            /// </summary>
            public static async Task FillMudTextAreaAsync(IPage page, string label, string value)
            {
                var textarea = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::textarea | xpath=../textarea");
                await textarea.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await textarea.FillAsync(value);
            }

            /// <summary>
            /// Fill out a MudAutocomplete by its Label and select the first matching option.
            /// </summary>
            public static async Task FillMudAutocompleteAsync(IPage page, string label, string searchText)
            {
                var input = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::input | xpath=../input");
                await input.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await input.FillAsync(searchText);
                await Task.Delay(500); // Wait for options to load

                // Wait and click on the first option of the popover
                await page.WaitForSelectorAsync(".mud-popover-open .mud-list-item", new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = 3000 });
                await page.ClickAsync(".mud-popover-open .mud-list-item >> nth=0");
            }

            /// <summary>
            /// Checks to see if a MudTextField contains a validation error.
            /// </summary>
            public static async Task<bool> HasValidationErrorAsync(IPage page, string label)
            {
                var errorElement = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::p[contains(@class,'mud-input-error')] | xpath=../p[contains(@class,'mud-input-error')]");
                var count = await errorElement.CountAsync();
                return count > 0;
            }

            /// <summary>
            /// Gets the validation error message text for a MudTextField.
            /// </summary>
            public static async Task<string?> GetValidationErrorMessageAsync(IPage page, string label)
            {
                var errorElement = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::p[contains(@class,'mud-input-error')] | xpath=../p[contains(@class,'mud-input-error')]");
                var count = await errorElement.CountAsync();
                return count > 0 ? await errorElement.TextContentAsync() : null;
            }

            /// <summary>
            /// Click on a MudIconButton by title or icon.
            /// </summary>
            public static async Task ClickMudIconButtonAsync(IPage page, string titleOrIcon)
            {
                var button = page.Locator($"button.mud-icon-button[title='{titleOrIcon}'], button.mud-icon-button:has(.mud-icon-root:has-text('{titleOrIcon}'))");
                await button.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await button.ClickAsync();
            }

            /// <summary>
            /// Click on a MudTabs tab using its text.
            /// </summary>
            public static async Task ClickMudTabAsync(IPage page, string tabText)
            {
                var tab = page.Locator($".mud-tabs .mud-tab:has-text('{tabText}')");
                await tab.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await tab.ClickAsync();
            }

            /// <summary>
            /// Wait for a MudProgressCircular or MudProgressLinear to disappear (indicating end loading).
            /// </summary>
            public static async Task WaitForLoadingToFinishAsync(IPage page, int timeoutMs = 10000)
            {
                try
                {
                    await page.WaitForSelectorAsync(".mud-progress-circular, .mud-progress-linear", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = timeoutMs });
                }
                catch
                {
                    // If there is no charging indicator, continue
                }
            }

            /// <summary>
            /// Filter a MudTable using a lookup MudTextField.
            /// </summary>
            public static async Task FilterMudTableAsync(IPage page, string searchLabel, string searchText)
            {
                await FillMudTextFieldAsync(page, searchLabel, searchText);
                await Task.Delay(500); // Wait for the filter to be applied
            }

            /// <summary>
            /// Counts the number of rows visible in a MudTable.
            /// </summary>
            public static async Task<int> CountMudTableRowsAsync(IPage page, string? tableSelector = null)
            {
                var selector = tableSelector != null
                    ? $"{tableSelector} tbody tr"
                    : ".mud-table tbody tr";
                return await page.Locator(selector).CountAsync();
            }

            /// <summary>
            /// Click on the "Next" pagination button on a MudTable.
            /// </summary>
            public static async Task ClickMudTableNextPageAsync(IPage page)
            {
                var nextButton = page.Locator(".mud-table-pagination button[aria-label='Next']");
                await nextButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await nextButton.ClickAsync();
            }

            /// <summary>
            /// Click on the "Previous" pagination button on a MudTable.
            /// </summary>
            public static async Task ClickMudTablePreviousPageAsync(IPage page)
            {
                var prevButton = page.Locator(".mud-table-pagination button[aria-label='Previous']");
                await prevButton.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await prevButton.ClickAsync();
            }

            /// <summary>
            /// Check if a MudButton is disabled.
            /// </summary>
            public static async Task<bool> IsMudButtonDisabledAsync(IPage page, string buttonText)
            {
                var button = page.Locator($"button.mud-button:has-text('{buttonText}')");
                var disabled = await button.GetAttributeAsync("disabled");
                return disabled != null;
            }

            /// <summary>
            /// Wait for a MudBlazor item to be visible.
            /// </summary>
            public static async Task WaitForElementAsync(IPage page, string selector, int timeoutMs = 5000)
            {
                await page.WaitForSelectorAsync(selector, new PageWaitForSelectorOptions { State = WaitForSelectorState.Visible, Timeout = timeoutMs });
            }

            /// <summary>
            /// Click on a MudChip by its text.
            /// </summary>
            public static async Task ClickMudChipAsync(IPage page, string chipText)
            {
                var chip = page.Locator($".mud-chip:has-text('{chipText}')");
                await chip.WaitForAsync(new LocatorWaitForOptions { State = WaitForSelectorState.Visible, Timeout = 5000 });
                await chip.ClickAsync();
            }

            /// <summary>
            /// Gets the current value of a MudTextField by its label.
            /// </summary>
            public static async Task<string?> GetMudTextFieldValueAsync(IPage page, string label)
            {
                var input = page.Locator($"label.mud-input-label:has-text('{label}')").Locator("xpath=following-sibling::input | xpath=../input");
                return await input.InputValueAsync();
            }

            /// <summary>
            /// Check if a MudDialog is visible.
            /// </summary>
            public static async Task<bool> IsMudDialogVisibleAsync(IPage page, string? titleText = null)
            {
                var selector = titleText != null
                    ? $".mud-dialog .mud-dialog-title:has-text('{titleText}')"
                    : ".mud-dialog";
                return await page.IsVisibleAsync(selector);
            }

            /// <summary>
            /// Click on the "Save" button on a MudDialog.
            /// </summary>
            public static async Task SaveMudDialogAsync(IPage page)
            {
                await ClickMudButtonAsync(page, "Save");
                await Task.Delay(500); // Wait for the save to be processed
            }

            /// <summary>
            /// Click the "OK" button on a confirmation MudDialog.
            /// </summary>
            public static async Task ConfirmMudDialogAsync(IPage page)
            {
                await ClickMudButtonAsync(page, "OK");
                await Task.Delay(500);
            }

            /// <summary>
            /// Espera a que un MudDialog se cierre.
            /// </summary>
            public static async Task WaitForMudDialogToCloseAsync(IPage page, int timeoutMs = 5000)
            {
                await page.WaitForSelectorAsync(".mud-dialog", new PageWaitForSelectorOptions { State = WaitForSelectorState.Hidden, Timeout = timeoutMs });
            }
     }
}
