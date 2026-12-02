/**
 * The page to return to after login, from ?next=. Only paths inside this app are accepted, so a crafted
 * link cannot send the user to another site after they log in (open redirect).
 */
export function safeNext(value: string | null): string {
  return value && value.startsWith('/') && !value.startsWith('//') ? value : '/'
}
