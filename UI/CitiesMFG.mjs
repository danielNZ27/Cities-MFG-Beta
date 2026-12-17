const React = window.React;
const api = window["cs2/api"];
const ui = window["cs2/ui"];
const pending = api.bindValue("CitiesMFG", "SetupPending", false);

export const hasCSS = false;

function setupNavigation(Navigation) {
    return function SetupNavigation(props) {
        const available = api.useValue(pending);
        const dialogs = React.useContext(ui.DialogStack);
        const children = React.Children.toArray(props.children);
        if (available) {
            children.unshift(React.createElement(ui.MenuButton, {
                key: "cities-mfg-setup",
                onSelect: () => dialogs.showDialog(React.createElement(ui.ConfirmationDialog, {
                    title: "Finish Cities MFG setup",
                    message: "The game will close now. The mod will try to reopen it using Skyve or Steam; otherwise reopen it manually after installation. Continue?",
                    confirm: "Continue",
                    cancel: "Cancel",
                    cancellable: true,
                    onConfirm: () => api.trigger("CitiesMFG", "RestartForSetup")
                }))
            }, "Set up Cities MFG"));
        }
        return React.createElement(Navigation, props, ...children);
    };
}

export default function register(registry) {
    registry.extend("game-ui/menu/components/main-menu-screen/main-menu-screen.tsx", "MainMenuNavigation", setupNavigation);
}
