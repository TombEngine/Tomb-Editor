These are proposals, not built-in themes. They refine the built-in Dark theme and are kept here for the owner to review next to
preview images; the built-in Dark values in Theming/darkui-tokens.json are not changed by them.

darkui-dark-refined-a-color-theme.json ("DarkUI Dark (refined A)"): every border token that is #5C5C5C in Dark becomes #4F5355
(Color_Border, Color_Button_Border, Color_Input_Border, Color_Dropdown_Border, Color_Menu_Separator, Color_Toolbar_Border_Overlay_Hover),
and the hover overlay tokens that are white at alpha 0x26 become white at alpha 0x1A (Color_Overlay_Hover, Color_Button_Overlay_Hover,
Color_Button_Default_Overlay_Hover, Color_List_Overlay_Hover, Color_Menu_Overlay_Hover, Color_MenuBar_Overlay_Hover). Pressed and checked
overlays are unchanged. The matching VS Code keys follow the tokens.

darkui-dark-refined-b-color-theme.json ("DarkUI Dark (refined B)"): everything in A, plus the default button background is #4B6EAF
(Color_Button_Default_Background, button.background) with Color_Button_Default_Text #FFFFFF, and Color_Input_Background (input.background;
text boxes and lists) is #3F4244 instead of #45494A. The window surface #3C3F41 is unchanged.
