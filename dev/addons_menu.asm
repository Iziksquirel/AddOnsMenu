; AddOns Menu: the "AddOns" entry of the game's main menu (PERSONAL) and the page that it opens.
; Assembled by build.py into AddOnsMenu/Code.cs. The plugin fills in the table at the end. All game addresses are for
; client 0.1.825a. The blocks only note button presses, draw and play sounds; what is on a page is decided by the plugin.
bits 64
default rel
; --- the notes, shared with the plugin (AddOnsMenu/Menu.cs) ---
N_OPEN    equ 0x00                      ; 1 while the page is open
N_SOUND   equ 0x04                      ; a menu sound that the plugin asks for
N_PRESSES equ 0x08                      ; how many button presses were noted
N_QUEUE   equ 0x10                      ; the last 16 presses: buttons, and with repeats in the upper half
N_PAGE    equ 0x50                      ; the page to draw, or 0
N_LIKE    equ 0x58                      ; 1 = the plugin draws it itself, in Custom HUD's look
N_DRAWN   equ 0x5C                      ; goes up with every frame that the page is on screen
N_SCALE   equ 0x60                      ; the menu scale and the screen's shape
N_WIDE    equ 0x64
; --- the menu ---
STATE     equ 0x51D6                    ; 0 = the main menu
SHOWN     equ 0x5384                    ; FFh while no page such as Items is open
OPENING   equ 0x51BA                    ; 2 = the menu is open, neither opening nor closing
WINDOW    equ 0x3408                    ; -1 when no further window is open
CURSOR    equ 0x45D0                    ; the row of each state, 8 bytes each
SCALE     equ 0x5198
WIDE      equ 0x5379
CODE      equ 0x45                      ; the new entry (Notification Sounds has 40h to 43h, Flash Mail 44h)

        dd list, label, help, confirm, input, draw, table - $$     ; offsets for the plugin
        align 16
; End of the function that lists a menu's entries. r15d = state, the list at [rbp-58h] (capacity, pointer, count)
list:   test r15d, r15d
        jnz .game
        mov rax, [rbp-0x48]
        cmp rax, [rbp-0x58]
        jne .room
        lea rcx, [rbp-0x58]
        call [grow_bytes]
.room:  mov rax, [rbp-0x48]
        mov rcx, [rbp-0x50]
        mov rdx, rax                    ; before Log Out (1Ah), or last without it
        test rdx, rdx
        jz .here
        cmp byte [rcx+rdx-1], 0x1A
        jne .here
        mov byte [rcx+rdx], 0x1A
        dec rdx
.here:  mov byte [rcx+rdx], CODE
        inc rax
        mov [rbp-0x48], rax
.game:  mov rax, [rbp-0x48]
        mov [rbp-0x10], rax
        jmp [list_back]

; An entry's text. rsi = where the string goes, r8b = code
label:  mov rcx, rsi
        cmp r8b, CODE
        je .mine
        mov edx, r8d
        jmp [label_back]
.mine:  lea rdx, [t_label]
        mov r8d, t_label.end - t_label
        call string
        jmp [label_mine]

; The help line of the chosen entry. rdi = menu, r14 = state, the list at [rbp-28h], rcx + rax = where the game goes on
help:   mov rdx, [rdi+r14*8+CURSOR]
        mov r8, [rbp-0x20]
        cmp byte [r8+rdx], CODE
        je .mine
        add rax, rcx
        jmp rax
.mine:  lea rdx, [t_help]
        mov eax, t_help.end - t_help
        jmp [help_mine]

; Confirm in a menu. rsi = menu, rdi = the entries, their count at [rbp-50h]
confirm: movzx ecx, word [rsi+STATE]
        test ecx, ecx
        jnz .game
        mov rax, [rsi+CURSOR]
        cmp rax, [rbp-0x50]
        jae .game
        cmp byte [rdi+rax], CODE
        je .mine
.game:  jmp [confirm_back]
.mine:  mov rax, [notes]
        mov qword [rax+N_PAGE], 0
        mov dword [rax+N_OPEN], 1
        mov rcx, rsi
        mov edx, 0x12
        call [sound]
        jmp [confirm_mine]              ; frees the list and ends

; A frame with the menus' buttons. rdi = menu, r12d = buttons pressed now, r15d = the same with repeats
input:  push rsi
        push r8
        mov rsi, [notes]
        sub rsp, 0x20
        mov edx, [rsi+N_SOUND]
        test edx, edx
        jz .quiet
        mov dword [rsi+N_SOUND], 0
        mov rcx, rdi
        call [sound]
.quiet: call valid
        jz .end
        mov eax, r12d
        or eax, r15d
        jz .none
        movzx eax, r12w
        mov ecx, r15d
        shl ecx, 16
        or eax, ecx
        mov ecx, [rsi+N_PRESSES]
        and ecx, 15
        mov [rsi+rcx*4+N_QUEUE], eax
        inc dword [rsi+N_PRESSES]
.none:  xor r12d, r12d                  ; the menu itself sees no button
        xor r15d, r15d
.end:   add rsp, 0x20
        pop r8
        pop rsi
        lea rcx, [rbp+0x150]
        jmp [input_back]

; Is the page open, and the main menu still behind it? rdi = menu, rsi = notes. Zero flag = no. Uses rax
valid:  cmp dword [rsi+N_OPEN], 0
        je .no
        cmp word [rdi+OPENING], 2
        jne .close
        cmp word [rdi+STATE], 0
        jne .close
        cmp byte [rdi+SHOWN], 0xFF
        jne .close
        cmp qword [rdi+WINDOW], -1
        jne .close
        test esp, esp
        ret
.close: xor eax, eax
        mov [rsi+N_OPEN], eax
        mov [rsi+N_PAGE], rax
.no:    xor eax, eax
        ret

; Makes the game's own kind of string. rcx = where it goes, rdx = text, r8d = length. Returns rcx
string: push rsi
        push rdi
        push rbx
        sub rsp, 0x20
        mov rsi, rcx
        mov rdi, rdx
        mov ebx, r8d
        xor edx, edx
        call [alloc]
        test rax, rax
        jnz .got
        xor ebx, ebx
        lea eax, [rbx+1]
.got:   mov [rsi], rbx
        mov [rsi+8], rax
        mov [rsi+0x10], rbx
.copy:  test ebx, ebx
        jz .end
        mov cl, [rdi+rbx-1]
        mov [rax+rbx-1], cl
        dec ebx
        jmp .copy
.end:   mov rax, rsi
        add rsp, 0x20
        pop rbx
        pop rdi
        pop rsi
        ret

; Gives memory back to the game's heap. rcx = memory
free:   push rbx
        sub rsp, 0x20
        mov rbx, rcx
        mov rax, [heap]
        call [rax]
        mov rcx, rax
        xor edx, edx
        mov r8, rbx
        mov rax, [heap_free]
        call [rax]
        add rsp, 0x20
        pop rbx
        ret

; One of the windows that the game shows alone. rcx = menu, rdx and r8 = where to draw. Returns al = 1 when it was drawn
V       equ 0x40                        ; the window's parts and look
I       equ 0xC0                        ; walks over the parts
O       equ 0xF0                        ; the finished parts
M       equ 0x110                       ; screen size
draw:   mov rax, [notes]
        cmp dword [rax+N_OPEN], 0
        jne .ours
.game:  push rbp
        push r15
        push r14
        jmp [draw_back]
.ours:  push rbp
        push rsi
        push rdi
        push rbx
        push r12
        sub rsp, 0x140
        mov rbp, rcx
        mov r12, rdx
        mov rbx, r8
        mov rdi, rcx
        mov rsi, rax
        call valid
        jz .not
        mov rdi, [rsi+N_PAGE]
        test rdi, rdi
        jnz .show
.not:   mov rcx, rbp
        mov rdx, r12
        mov r8, rbx
        add rsp, 0x140
        pop r12
        pop rbx
        pop rdi
        pop rsi
        pop rbp
        jmp .game

.show:
        mov eax, [rbp+SCALE]
        mov [rsi+N_SCALE], eax
        movzx eax, byte [rbp+WIDE]
        mov [rsi+N_WIDE], eax
        inc dword [rsi+N_DRAWN]
        cmp dword [rsi+N_LIKE], 0
        jne .end                        ; the game shows nothing else, as with a window of its own
        mov rsi, r12                    ; rsi, rbx = where to draw, rdi = page
.texts: mov ebp, [rdi]
        lea r12, [rdi+0x30]
.text:  test ebp, ebp
        jz .window
        movss xmm3, [r12]
        mov eax, [r12+4]
        mov [rsp+0x20], eax
        mov eax, [r12+8]
        mov [rsp+0x38], eax
        mov eax, [r12+12]
        mov [rsp+0x30], rax
        mov rax, [r12+16]
        mov [rsp+0x28], rax
        mov rcx, rsi
        mov rdx, rbx
        mov r8d, 0x80
        call [draw_text]
        add r12, 24
        dec ebp
        jmp .text

.window: xor edx, edx
        mov r8d, 0x40*0x78
        call [alloc]
        test rax, rax
        jz .end                         ; no window this frame
        mov [rsp+V+8], rax
        mov qword [rsp+V], 0x40
        xorps xmm0, xmm0
        movups [rsp+V+0x10], xmm0
        movups [rsp+V+0x20], xmm0
        movups [rsp+V+0x30], xmm0       ; also the shift at +38h, or the window lands anywhere
        movups [rsp+V+0x50], xmm0
        movups [rsp+V+0x60], xmm0
        movups [rsp+V+0x68], xmm0
        mov dword [rsp+V+0x28], __float32__(39.0)
        mov eax, [rdi+4]
        mov [rsp+V+0x2C], eax
        mov dword [rsp+V+0x30], __float32__(14.0)
        mov dword [rsp+V+0x34], __float32__(16.0)
        movups xmm0, [cells]
        movups [rsp+V+0x44], xmm0
        mov dword [rsp+V+0x40], 0
        mov dword [rsp+V+0x54], 0x12
        mov dword [rsp+V+0x5C], 0x80
        mov word [rsp+V+0x6F], 0x8080
        mov byte [rsp+V+0x71], 0x80
        mov edx, 1
        xor r8d, r8d
        mov eax, 0x031D0602
        call .row
        mov edx, 3
        mov r8d, [rdi+8]
        mov eax, 0x091D0108
        call .row
        mov edx, 2
        xor r8d, r8d
        mov eax, 0x051D0704
        call .row
        mov eax, [rdi+4]                ; the title sits on the upper edge
        mov dword [rsp+V+0x28], __float32__(39.0)
        mov [rsp+V+0x2C], eax
        lea rcx, [rsp+V]
        mov rdx, [rdi+0x10]
        mov r8d, [rdi+0x18]
        call [set_title]

        mov rax, [rsp+V+8]
        mov rcx, [rsp+V+0x10]
        mov qword [rsp+V+0x10], 0
        imul rdx, rcx, 0x78
        add rdx, rax
        mov [rsp+I], rax
        mov [rsp+I+8], rdx
        lea rax, [rsp+V]
        mov [rsp+I+0x10], rax
        mov [rsp+I+0x18], rcx
        mov qword [rsp+I+0x20], 0
        lea rcx, [rsp+O]
        lea rdx, [rsp+I]
        call [finish]
        cmp qword [rsp+O+0x10], 0
        je .free
        mov dword [rsp+0x20], __float32__(384.0)
        mov dword [rsp+0x28], __float32__(1.0)
        mov dword [rsp+0x30], 0x3F5B6DB7
        movss xmm3, [width]
        xorps xmm1, xmm1
        xorps xmm2, xmm2
        lea rcx, [rsp+M]
        call [screen]
        mov dword [rsp+0x20], __float32__(1.0)
        lea rax, [rsp+M]
        mov [rsp+0x28], rax
        mov word [rsp+0x30], 0xF2
        mov rcx, [rsp+O+8]
        mov rdx, [rsp+O+0x10]
        mov r8, rsi
        mov r9, rbx
        call [draw_window]
.free:  lea rbx, [rsp+O]
        call .drop
        lea rbx, [rsp+V]
        call .drop
.end:   add rsp, 0x140
        pop r12
        pop rbx
        pop rdi
        pop rsi
        pop rbp
        mov eax, 1
        ret

; A kind of row: edx = its number, r8d = how often, eax = the pieces it is made of. The caller's [rsp+20h] and on are used.
.row:   mov [rsp+8+I], eax
        mov byte [rsp+8+I+4], 0xFF
        mov qword [rsp+8+0x20], 5
        lea rcx, [rsp+8+V]
        lea r9, [rsp+8+I]
        jmp [add_row]

; Frees a list of parts. rbx = the list (capacity, pointer, count)
.drop:  push rsi
        push rdi
        push r12
        sub rsp, 0x20
        mov rdi, [rbx+8]
        mov rsi, [rbx+0x10]
        mov r12, rdi
.part:  test rsi, rsi
        jz .list
        mov rax, [rdi]
        inc rax
        cmp rax, 1
        jbe .skip                       ; -1 or 0: nothing of its own
        mov rcx, [rdi+8]
        call free
.skip:  add rdi, 0x78
        dec rsi
        jmp .part
.list:  cmp qword [rbx], 0
        je .out
        mov rcx, r12
        call free
.out:   add rsp, 0x20
        pop r12
        pop rdi
        pop rsi
        ret

        align 16
cells:  dd 0xE, 0x10, 0, 0
width:  dd 512.0
t_label: db "AddOns"
.end:
t_help: db "The options of your addons."
.end:
        align 8
table:
notes:          dq 0
sound:          dq 0
alloc:          dq 0
heap:           dq 0
heap_free:      dq 0
grow_bytes:     dq 0
draw_text:      dq 0
add_row:        dq 0
set_title:      dq 0
finish:         dq 0
screen:         dq 0
draw_window:    dq 0
list_back:      dq 0
label_back:     dq 0
label_mine:     dq 0
help_mine:      dq 0
confirm_back:   dq 0
confirm_mine:   dq 0
input_back:     dq 0
draw_back:      dq 0
