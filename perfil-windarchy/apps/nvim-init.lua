-- Neovim mínimo con la paleta Tokyo Night del perfil Windarchy, sin plugins (no hace falta Git).
-- instalar-apps.ps1 lo copia a %LOCALAPPDATA%\nvim\init.lua y no pisa uno que ya exista.
vim.g.mapleader = " "
local o = vim.opt
o.number = true
o.relativenumber = true
o.termguicolors = true
o.signcolumn = "yes"
o.cursorline = true
o.expandtab = true
o.shiftwidth = 2
o.tabstop = 2
o.ignorecase = true
o.smartcase = true
o.clipboard = "unnamedplus"
o.mouse = "a"
o.scrolloff = 6
o.splitright = true
o.splitbelow = true

-- Colores
local c = {
  bg = "#1a1b26", bg_dark = "#16161e", bg_hl = "#292e42", fg = "#c0caf5", fg_dim = "#a9b1d6",
  comment = "#565f89", gutter = "#3b4261", blue = "#7aa2f7", cyan = "#7dcfff", green = "#9ece6a",
  magenta = "#bb9af7", orange = "#ff9e64", red = "#f7768e", yellow = "#e0af68", teal = "#1abc9c",
  sel = "#283457",
}
vim.cmd("highlight clear")
vim.g.colors_name = "mosaico-tokyonight"
local hl = function(g, v) vim.api.nvim_set_hl(0, g, v) end
hl("Normal", { fg = c.fg, bg = c.bg })
hl("NormalFloat", { fg = c.fg, bg = c.bg_dark })
hl("FloatBorder", { fg = c.blue, bg = c.bg_dark })
hl("CursorLine", { bg = c.bg_hl })
hl("CursorLineNr", { fg = c.orange, bold = true })
hl("LineNr", { fg = c.gutter })
hl("SignColumn", { bg = c.bg })
hl("Visual", { bg = c.sel })
hl("Search", { fg = c.bg, bg = c.blue })
hl("IncSearch", { fg = c.bg, bg = c.orange })
hl("StatusLine", { fg = c.fg_dim, bg = c.bg_dark })
hl("StatusLineNC", { fg = c.gutter, bg = c.bg_dark })
hl("WinSeparator", { fg = c.bg_dark, bold = true })
hl("Pmenu", { fg = c.fg, bg = c.bg_dark })
hl("PmenuSel", { bg = c.bg_hl })
hl("MatchParen", { fg = c.orange, bold = true })
hl("Comment", { fg = c.comment, italic = true })
hl("Constant", { fg = c.orange })
hl("String", { fg = c.green })
hl("Character", { fg = c.green })
hl("Number", { fg = c.orange })
hl("Boolean", { fg = c.orange })
hl("Identifier", { fg = c.magenta })
hl("Function", { fg = c.blue })
hl("Statement", { fg = c.magenta })
hl("Keyword", { fg = c.cyan, italic = true })
hl("Operator", { fg = c.cyan })
hl("PreProc", { fg = c.cyan })
hl("Type", { fg = c.teal })
hl("Special", { fg = c.blue })
hl("Delimiter", { fg = c.fg_dim })
hl("Title", { fg = c.blue, bold = true })
hl("Directory", { fg = c.blue })
hl("Error", { fg = c.red })
hl("ErrorMsg", { fg = c.red })
hl("WarningMsg", { fg = c.yellow })
hl("DiagnosticError", { fg = c.red })
hl("DiagnosticWarn", { fg = c.yellow })
hl("DiagnosticInfo", { fg = c.blue })
hl("DiagnosticHint", { fg = c.teal })
hl("DiffAdd", { bg = "#20303b" })
hl("DiffChange", { bg = "#1f2231" })
hl("DiffDelete", { bg = "#37222c" })
hl("@variable", { fg = c.fg })
hl("@property", { fg = c.green })
hl("@keyword.function", { fg = c.magenta })
